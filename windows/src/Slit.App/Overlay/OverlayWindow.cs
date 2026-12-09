using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Slit.App.Native;
using Slit.App.Platform;

namespace Slit.App.Overlay;

/// <summary>
/// A borderless, transparent window over one whole monitor that Slit draws
/// on. The pointer passes straight through it, it never takes focus, and it
/// is left out of screen captures so Slit never reads its own dimming.
/// </summary>
internal sealed class OverlayWindow : Window
{
    private readonly IntPtr _handle;
    private RectPx? _covered;

    public OverlayWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        IsHitTestVisible = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = 0;
        Top = 0;
        Width = 1;
        Height = 1;
        Title = "Slit overlay";

        View = new OverlayView();
        Content = View;

        _handle = new WindowInteropHelper(this).EnsureHandle();
        var style = NativeMethods.GetWindowLongPtr(_handle, NativeMethods.GWL_EXSTYLE).ToInt64();
        var clickThrough = style
            | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_LAYERED
            | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_NOACTIVATE;
        NativeMethods.SetWindowLongPtr(_handle, NativeMethods.GWL_EXSTYLE, new IntPtr(clickThrough));

        SetExcludedFromCapture(true);
    }

    public OverlayView View { get; }

    /// <summary>
    /// Leave the overlay out of screen captures, or put it back in. It is left
    /// out at all times except when the self-test photographs it on purpose:
    /// otherwise the loading bubble and the dimming would be read back as
    /// part of the page.
    /// </summary>
    /// <returns>False when Windows refused the change.</returns>
    public bool SetExcludedFromCapture(bool excluded)
    {
        var affinity = excluded ? NativeMethods.WDA_EXCLUDEFROMCAPTURE : NativeMethods.WDA_NONE;
        if (NativeMethods.SetWindowDisplayAffinity(_handle, affinity)) return true;

        Log.Error($"Could not change whether the overlay is captured (error {Marshal.GetLastWin32Error()})");
        return false;
    }

    /// <summary>Show the overlay over <paramref name="monitor"/>, above every other window.</summary>
    public void ShowOn(MonitorContext monitor)
    {
        if (!IsVisible) Show();
        if (_covered == monitor.Bounds) return;

        // Twice: arriving on a monitor with a different scale makes Windows
        // resize the window once on its own, so the first call can land at the
        // wrong size. The second finds the scale already settled.
        Cover(monitor.Bounds);
        Cover(monitor.Bounds);
        _covered = monitor.Bounds;
    }

    public void HideOverlay()
    {
        if (IsVisible) Hide();
    }

    private void Cover(RectPx bounds)
    {
        var moved = NativeMethods.SetWindowPos(
            _handle, NativeMethods.HWND_TOPMOST,
            bounds.Left, bounds.Top, bounds.Width, bounds.Height, NativeMethods.SWP_NOACTIVATE);
        if (!moved) Log.Error($"Could not place the overlay (error {Marshal.GetLastWin32Error()})");
    }
}
