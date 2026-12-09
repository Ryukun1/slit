using System;
using System.Threading.Tasks;
using Slit.App.Detection;
using Slit.App.Platform;

namespace Slit.App.Session;

/// <summary>What the hover preview needs from the session it belongs to.</summary>
internal interface IHoverPreviewHost
{
    bool IsSelecting { get; }
    bool IsHoverPreviewEnabled { get; }

    /// <summary>The same pass a Ctrl+click runs, so the outline and the click agree.</summary>
    Task<DetectionResult> ScanAsync(int x, int y);

    void ShowPreview(DetectionResult scan, int x, int y);
    void UpdatePreview(int x, int y);
    void ClearPreview();
}

/// <summary>
/// Finds the paragraphs under the pointer while Ctrl is held, so the overlay
/// can outline the one a click would select before the click happens.
///
/// Detection means a screen capture and a recognition pass, so it is not run
/// for every Ctrl press: only once Ctrl has been held for a moment, and never
/// when the press turns out to be a keyboard shortcut.
///
/// Used from the UI thread only.
/// </summary>
internal sealed class HoverPreview
{
    /// <summary>How long Ctrl must be held before detecting; Ctrl+C and Ctrl+V never reach it.</summary>
    private static readonly TimeSpan HoldDelay = TimeSpan.FromMilliseconds(200);
    /// <summary>Quiet period after scrolling before detecting again.</summary>
    private static readonly TimeSpan SettleDelay = TimeSpan.FromMilliseconds(250);
    /// <summary>How often a moving pointer is checked for having changed window.</summary>
    private static readonly TimeSpan WindowCheckInterval = TimeSpan.FromMilliseconds(150);

    private readonly IHoverPreviewHost _host;
    /// <summary>True from Ctrl going down until it is released or the press is cancelled.</summary>
    private bool _isArmed;
    /// <summary>Bumped whenever earlier work becomes irrelevant.</summary>
    private int _generation;
    private (int X, int Y) _latestPointer;
    /// <summary>The window the current paragraphs came from; unset until a scan lands.</summary>
    private bool _hasScan;
    private RectPx? _scannedWindow;
    private DateTime _lastWindowCheck = DateTime.MinValue;

    public HoverPreview(IHoverPreviewHost host)
    {
        _host = host;
    }

    /// <summary>Ctrl went down with the pointer at this screen pixel.</summary>
    public void Begin(int x, int y)
    {
        Cancel();
        if (!_host.IsHoverPreviewEnabled) return;
        _isArmed = true;
        ScheduleScan(x, y, HoldDelay);
    }

    /// <summary>The pointer moved while Ctrl is held.</summary>
    public void PointerMoved(int x, int y)
    {
        if (!_isArmed) return;
        _latestPointer = (x, y);
        // No result yet: the pending scan reads the latest pointer when it runs.
        if (!_hasScan) return;

        _host.UpdatePreview(x, y);

        var now = DateTime.UtcNow;
        if (now - _lastWindowCheck < WindowCheckInterval) return;
        _lastWindowCheck = now;
        if (WindowFinder.FrameAt(x, y) != _scannedWindow)
        {
            // These paragraphs belong to a window the pointer has left.
            _host.ClearPreview();
            ScheduleScan(x, y, TimeSpan.Zero);
        }
    }

    /// <summary>The page under the pointer scrolled, so the outline no longer lines up.</summary>
    public void ContentMoved(int x, int y)
    {
        if (!_isArmed) return;
        _host.ClearPreview();
        ScheduleScan(x, y, SettleDelay);
    }

    /// <summary>Ctrl was released, or the press became a click or a shortcut.</summary>
    public void Cancel()
    {
        Abandon();
        _host.ClearPreview();
    }

    /// <summary>Stop all pending work without touching the screen.</summary>
    public void Abandon()
    {
        _isArmed = false;
        _generation++;
        _hasScan = false;
        _scannedWindow = null;
    }

    private async void ScheduleScan(int x, int y, TimeSpan delay)
    {
        var expected = ++_generation;
        _latestPointer = (x, y);
        _hasScan = false;
        _scannedWindow = null;

        try
        {
            if (delay > TimeSpan.Zero) await Task.Delay(delay);
            if (!IsCurrent(expected)) return;

            var scan = await _host.ScanAsync(_latestPointer.X, _latestPointer.Y);
            // Ctrl may have been released, or the page scrolled, while it ran.
            if (!IsCurrent(expected)) return;

            _hasScan = true;
            _scannedWindow = scan.Window;
            _host.ShowPreview(scan, _latestPointer.X, _latestPointer.Y);
        }
        catch (Exception ex)
        {
            // The preview is a convenience: without it a click still works.
            Log.Error("The hover preview could not read the screen", ex);
        }
    }

    private bool IsCurrent(int expected) => _generation == expected && _isArmed && _host.IsSelecting;
}
