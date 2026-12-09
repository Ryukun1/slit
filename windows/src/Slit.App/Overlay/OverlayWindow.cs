using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Slit.App.Native;
using Slit.App.Platform;

namespace Slit.App.Overlay;

/// <summary>
/// A borderless, transparent window over one whole monitor that Slit draws
/// on. The pointer passes straight through it and it never takes focus.
///
/// Whatever captures the screen (screen sharing, recordings, remote-desktop
/// tools) sees the overlay only while it shows something meant to be seen,
/// and never while Slit itself is reading the screen: see
/// <see cref="SetSharedWithCaptures"/> and <see cref="HideFromCaptureAsync"/>.
/// </summary>
internal sealed class OverlayWindow : Window
{
    /// <summary>Screen redraws to wait for before a capture no longer shows the overlay.</summary>
    private const int RedrawsToWaitFor = 2;
    /// <summary>What to wait per redraw when Windows cannot say when one has happened.</summary>
    private static readonly TimeSpan FallbackRedrawWait = TimeSpan.FromMilliseconds(20);

    private readonly IntPtr _handle;
    private RectPx? _covered;
    private bool _showsSharedContent;
    private int _captureHides;
    private bool _isExcludedFromCapture;
    /// <summary>Done once captures have stopped showing the overlay.</summary>
    private Task _outOfCaptures = Task.CompletedTask;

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

        // Out of captures until there is something to share, so the first
        // read of the screen never has to wait for the overlay to leave it.
        _isExcludedFromCapture = SetExcludedFromCapture(true);

        // When the monitor's scale changes, Windows resizes the window by
        // itself and leaves part of the monitor uncovered. Put it back once
        // Windows has finished.
        DpiChanged += (_, _) => Dispatcher.InvokeAsync(CoverAgain);
    }

    public OverlayView View { get; }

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
        // Placed afresh next time: the monitor may have changed meanwhile,
        // and another window may have been put above this one.
        _covered = null;
    }

    /// <summary>
    /// Say whether what the overlay shows now is for other programs to
    /// capture too. UI thread only.
    /// </summary>
    public void SetSharedWithCaptures(bool shared)
    {
        _showsSharedContent = shared;
        ApplyCaptureState();
    }

    /// <summary>
    /// Keep the overlay out of screen captures until the result is disposed,
    /// so Slit never reads its own loading bubble or dimming back as part of
    /// the page. Completes once captures no longer show the overlay.
    ///
    /// Calls may overlap; the overlay comes back when the last one is
    /// disposed. UI thread only.
    /// </summary>
    public async Task<IDisposable> HideFromCaptureAsync()
    {
        _captureHides++;
        ApplyCaptureState();
        try
        {
            await _outOfCaptures;
        }
        catch
        {
            EndCaptureHide();
            throw;
        }
        return new CaptureHide(this);
    }

    private void EndCaptureHide()
    {
        _captureHides--;
        ApplyCaptureState();
    }

    private void ApplyCaptureState()
    {
        var exclude = !_showsSharedContent || _captureHides > 0;
        if (exclude == _isExcludedFromCapture) return;
        if (!SetExcludedFromCapture(exclude)) return;

        _isExcludedFromCapture = exclude;
        // Leaving captures takes effect when Windows next redraws the screen;
        // until then a capture still shows what the overlay had on it.
        if (exclude) _outOfCaptures = Task.Run(WaitForScreenRedraw);
    }

    /// <returns>False when Windows refused the change.</returns>
    private bool SetExcludedFromCapture(bool excluded)
    {
        var affinity = excluded ? NativeMethods.WDA_EXCLUDEFROMCAPTURE : NativeMethods.WDA_NONE;
        if (NativeMethods.SetWindowDisplayAffinity(_handle, affinity)) return true;

        Log.Error($"Could not change whether the overlay is captured (error {Marshal.GetLastWin32Error()})");
        return false;
    }

    private static void WaitForScreenRedraw()
    {
        for (var redraw = 0; redraw < RedrawsToWaitFor; redraw++)
        {
            // DwmFlush returns when the next redraw is done.
            if (NativeMethods.DwmFlush() != 0) Thread.Sleep(FallbackRedrawWait);
        }
    }

    private void CoverAgain()
    {
        if (_covered is { } bounds && IsVisible) Cover(bounds);
    }

    private void Cover(RectPx bounds)
    {
        var moved = NativeMethods.SetWindowPos(
            _handle, NativeMethods.HWND_TOPMOST,
            bounds.Left, bounds.Top, bounds.Width, bounds.Height, NativeMethods.SWP_NOACTIVATE);
        if (!moved) Log.Error($"Could not place the overlay (error {Marshal.GetLastWin32Error()})");
    }

    /// <summary>One caller's hold on <see cref="HideFromCaptureAsync"/>.</summary>
    private sealed class CaptureHide : IDisposable
    {
        private readonly OverlayWindow _overlay;
        private bool _isDisposed;

        public CaptureHide(OverlayWindow overlay)
        {
            _overlay = overlay;
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            if (_overlay.Dispatcher.CheckAccess()) _overlay.EndCaptureHide();
            else _overlay.Dispatcher.InvokeAsync(_overlay.EndCaptureHide);
        }
    }
}
