using System;
using System.Runtime.InteropServices;
using System.Threading;
using Slit.App.Native;

namespace Slit.App.Platform;

/// <summary>
/// Receives keyboard and mouse input from anywhere on the desktop. Every
/// method is called on the hook thread and must return at once: Windows
/// holds the user's input until it does.
/// </summary>
internal interface IInputSink
{
    /// <returns>True to keep the click from the window under the pointer.</returns>
    bool OnLeftButton(bool isDown, int x, int y);

    void OnMouseMove(int x, int y);

    void OnWheel(int x, int y);

    /// <returns>True to keep the key from the focused window.</returns>
    bool OnKey(bool isDown, int virtualKey, int scanCode);
}

/// <summary>
/// System-wide keyboard and mouse hooks, on a thread of their own so that
/// input is never held up by whatever the app's main thread is doing.
///
/// If anything goes wrong in a callback the event is passed on untouched:
/// a fault in Slit must never cost the user a click or a key press.
/// </summary>
internal sealed class InputHooks : IDisposable
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);
    private static readonly IntPtr Keep = new(1);

    private readonly IInputSink _sink;
    // Held in fields so the delegates outlive the native hooks that call them.
    private readonly NativeMethods.HookProc _mouseProc;
    private readonly NativeMethods.HookProc _keyboardProc;
    private readonly ManualResetEventSlim _started = new(false);
    private Thread? _thread;
    private uint _threadId;

    public InputHooks(IInputSink sink)
    {
        _sink = sink;
        _mouseProc = MouseProc;
        _keyboardProc = KeyboardProc;
    }

    /// <returns>False if Windows refused the hooks; Slit cannot react to input then.</returns>
    public bool Start()
    {
        if (_thread is not null) return true;

        var installed = false;
        _thread = new Thread(() => Run(ok => installed = ok))
        {
            IsBackground = true,
            Name = "Slit input hooks",
        };
        _thread.Start();
        return _started.Wait(StartTimeout) && installed;
    }

    public void Dispose()
    {
        if (_thread is { } thread)
        {
            NativeMethods.PostThreadMessage(_threadId, NativeMethods.WM_QUIT, UIntPtr.Zero, IntPtr.Zero);
            if (!thread.Join(StopTimeout)) Log.Error("The input hook thread did not stop in time");
            _thread = null;
        }
        _started.Dispose();
    }

    private void Run(Action<bool> reportInstalled)
    {
        _threadId = NativeMethods.GetCurrentThreadId();
        var module = NativeMethods.GetModuleHandle(null);
        var mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, module, 0);
        var mouseError = Marshal.GetLastWin32Error();
        var keyboardHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyboardProc, module, 0);
        var keyboardError = Marshal.GetLastWin32Error();

        var installed = mouseHook != IntPtr.Zero && keyboardHook != IntPtr.Zero;
        if (!installed)
        {
            Log.Error($"Could not install input hooks (mouse error {mouseError}, keyboard error {keyboardError})");
        }
        reportInstalled(installed);
        _started.Set();

        try
        {
            // Low-level hooks are delivered through this thread's message queue.
            while (NativeMethods.GetMessage(out var message, IntPtr.Zero, 0, 0) > 0)
            {
                NativeMethods.TranslateMessage(ref message);
                NativeMethods.DispatchMessage(ref message);
            }
        }
        finally
        {
            if (mouseHook != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(mouseHook);
            if (keyboardHook != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(keyboardHook);
        }
    }

    private IntPtr MouseProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            try
            {
                var data = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
                switch (wParam.ToInt32())
                {
                    case NativeMethods.WM_MOUSEMOVE:
                        _sink.OnMouseMove(data.pt.X, data.pt.Y);
                        break;
                    case NativeMethods.WM_LBUTTONDOWN:
                        if (_sink.OnLeftButton(isDown: true, data.pt.X, data.pt.Y)) return Keep;
                        break;
                    case NativeMethods.WM_LBUTTONUP:
                        if (_sink.OnLeftButton(isDown: false, data.pt.X, data.pt.Y)) return Keep;
                        break;
                    case NativeMethods.WM_MOUSEWHEEL:
                    case NativeMethods.WM_MOUSEHWHEEL:
                        _sink.OnWheel(data.pt.X, data.pt.Y);
                        break;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Mouse hook failed; the event was passed on", ex);
            }
        }
        return NativeMethods.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    private IntPtr KeyboardProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            try
            {
                var data = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                var message = wParam.ToInt32();
                var isDown = message is NativeMethods.WM_KEYDOWN or NativeMethods.WM_SYSKEYDOWN;
                var isUp = message is NativeMethods.WM_KEYUP or NativeMethods.WM_SYSKEYUP;
                if ((isDown || isUp) && _sink.OnKey(isDown, (int)data.vkCode, (int)data.scanCode))
                {
                    return Keep;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Keyboard hook failed; the key was passed on", ex);
            }
        }
        return NativeMethods.CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }
}
