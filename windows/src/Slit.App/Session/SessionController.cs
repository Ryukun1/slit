using System;
using System.Threading.Tasks;
using System.Windows.Threading;
using Slit.App.Detection;
using Slit.App.Native;
using Slit.App.Overlay;
using Slit.App.Platform;
using Slit.App.Settings;
using Slit.Core;

namespace Slit.App.Session;

/// <summary>
/// Turns keyboard and mouse input into a reading session and keeps the
/// overlay showing it.
///
/// Input arrives on the hook thread (the <see cref="IInputSink"/> methods),
/// which only decides whether Slit keeps an event and hands the rest to the
/// UI thread. Everything else here runs on the UI thread.
/// </summary>
internal sealed class SessionController : IInputSink, IHoverPreviewHost
{
    /// <summary>
    /// Scan code Windows gives the left Ctrl it invents whenever AltGr is
    /// pressed. That one is part of typing a character, not a Ctrl press.
    /// </summary>
    private const int AltGrControlScanCode = 0x21D;

    private readonly OverlayWindow _overlay;
    private readonly TextDetector _detector;
    private readonly SettingsStore _settings;
    private readonly Dispatcher _dispatcher;
    private readonly HoverPreview _hoverPreview;

    // UI thread only.
    private ReadingState _state = ReadingState.Initial;
    /// <summary>The monitor whose overlay coordinates the state is in.</summary>
    private MonitorContext? _monitor;

    // Shared with the hook thread, under _gate.
    private readonly object _gate = new();
    private ClickCapture _clickCapture = new();
    private (int X, int Y)? _pendingPointer;
    private volatile bool _keepsSessionKeys;

    // Hook thread only.
    private ControlKeys _control;

    public SessionController(OverlayWindow overlay, TextDetector detector, SettingsStore settings)
    {
        _overlay = overlay;
        _detector = detector;
        _settings = settings;
        _dispatcher = overlay.Dispatcher;
        _hoverPreview = new HoverPreview(this);

        _overlay.View.ApplySettings(settings.Current);
        settings.Changed += OnSettingsChanged;
    }

    public ReadingState State => _state;

    // MARK: Hook thread

    bool IInputSink.OnLeftButton(bool isDown, int x, int y)
    {
        // A click only starts a session if Ctrl really is down.
        if (isDown) ConfirmControlStillHeld();

        bool keepsEvent;
        lock (_gate)
        {
            // Decide before reacting: the reaction may end the session, and
            // the decision must reflect the panel as it was when the click
            // happened.
            var phase = isDown ? ClickCapture.Phase.Down : ClickCapture.Phase.Up;
            (keepsEvent, _clickCapture) = _clickCapture.After(phase, new PointD(x, y), modifierHeld: false);
        }
        if (isDown) _dispatcher.InvokeAsync(() => HandleLeftDown(x, y));
        return keepsEvent;
    }

    void IInputSink.OnMouseMove(int x, int y)
    {
        ConfirmControlStillHeld();

        // Hundreds of moves can arrive a second and only the latest matters,
        // so at most one hop to the UI thread is ever pending.
        bool hopAlreadyPending;
        lock (_gate)
        {
            hopAlreadyPending = _pendingPointer is not null;
            _pendingPointer = (x, y);
        }
        if (hopAlreadyPending) return;

        _dispatcher.InvokeAsync(
            () =>
            {
                (int X, int Y)? latest;
                lock (_gate)
                {
                    latest = _pendingPointer;
                    _pendingPointer = null;
                }
                if (latest is { } point) HandleMouseMove(point.X, point.Y);
            },
            DispatcherPriority.Input);
    }

    void IInputSink.OnWheel(int x, int y) => _dispatcher.InvokeAsync(() => HandleWheel(x, y));

    bool IInputSink.OnKey(bool isDown, int virtualKey, int scanCode)
    {
        if (virtualKey is NativeMethods.VK_LCONTROL or NativeMethods.VK_RCONTROL or NativeMethods.VK_CONTROL)
        {
            if (scanCode == AltGrControlScanCode) return false;

            // A Ctrl whose release never arrived would make this press look
            // like a key repeat and be ignored. Windows still reports the
            // keys as they were before this press, so ask first.
            if (isDown) ConfirmControlStillHeld();

            var wasHeld = _control.IsHeld;
            _control = _control.After(isRightKey: virtualKey == NativeMethods.VK_RCONTROL, isDown);
            // React to the edge, not the level: a held key repeats.
            if (_control.IsHeld != wasHeld) ReportControl(_control.IsHeld);
            return false;
        }

        if (!isDown) return false;

        // With Alt, Win or Shift down the key belongs to another shortcut
        // (Win+Up, Alt+Down, Shift+Esc): not Slit's to act on, nor to keep.
        // Keeping it would leave Windows with half a shortcut, and releasing
        // Win alone opens the Start menu.
        var isPlain = !IsOtherModifierDown();
        _dispatcher.InvokeAsync(() => HandleKeyDown(virtualKey, isPlain));

        // While a session is open its keys are Slit's: an arrow that also
        // reached the page would scroll the text out from under the slit.
        return _keepsSessionKeys && isPlain
            && virtualKey is NativeMethods.VK_ESCAPE or NativeMethods.VK_UP or NativeMethods.VK_DOWN;
    }

    /// <summary>
    /// Slit only knows Ctrl is down from the key events it has seen, and a
    /// release goes missing whenever Windows hides the keyboard from it
    /// (see <see cref="ControlKeys"/>). Left alone, the next plain click
    /// would open a session. So before Ctrl is relied on, ask Windows.
    /// </summary>
    private void ConfirmControlStillHeld()
    {
        if (!_control.IsHeld) return;

        _control = _control.ConfirmedBy(NativeMethods.IsKeyDown(NativeMethods.VK_CONTROL));
        if (!_control.IsHeld) ReportControl(isHeld: false);
    }

    /// <summary>Tell the UI thread that Ctrl went down or came up.</summary>
    private void ReportControl(bool isHeld)
    {
        // Only a press uses the position, to start the hover preview there.
        // If Windows will not give it, the corner of the screen does no harm,
        // and a release must get through whatever happens.
        if (!NativeMethods.GetCursorPos(out var pointer)) pointer = default;
        _dispatcher.InvokeAsync(() => HandleControl(isHeld, pointer.X, pointer.Y));
    }

    private static bool IsOtherModifierDown() =>
        NativeMethods.IsKeyDown(NativeMethods.VK_MENU)
        || NativeMethods.IsKeyDown(NativeMethods.VK_LWIN)
        || NativeMethods.IsKeyDown(NativeMethods.VK_RWIN)
        || NativeMethods.IsKeyDown(NativeMethods.VK_SHIFT);

    // MARK: UI thread

    /// <summary>Ctrl went down or came up.</summary>
    public void HandleControl(bool isHeld, int x, int y)
    {
        if (isHeld)
        {
            if (_state.Mode == AppMode.Idle)
            {
                Apply(Reading.BeginSelecting(_state));
                _hoverPreview.Begin(x, y);
            }
            else if (_state.Mode == AppMode.Active)
            {
                Apply(Reading.Deactivate(_state));
            }
            return;
        }

        _hoverPreview.Cancel();
        if (_state.Mode == AppMode.Selecting) Apply(Reading.Deactivate(_state));
    }

    public void HandleMouseMove(int x, int y)
    {
        if (_state.Mode == AppMode.Selecting)
        {
            _hoverPreview.PointerMoved(x, y);
        }
        else if (_state.Mode == AppMode.Active && _monitor is { } monitor)
        {
            Apply(Reading.UpdateActiveLine(_state, monitor.ToLocal(x, y).Y));
        }
    }

    public void HandleLeftDown(int x, int y)
    {
        // Taken before the preview is dropped: the paragraph outlined here.
        var outlined = OutlinedBlockAt(x, y);
        // The click decides; the preview has done its job.
        _hoverPreview.Cancel();

        switch (_state.Mode)
        {
            case AppMode.Selecting:
                var monitor = MonitorContext.FromPoint(x, y);
                var pointer = monitor.ToLocal(x, y);
                _monitor = monitor;
                Apply(Reading.BeginDetecting(_state, pointer));
                if (outlined is { } block)
                {
                    // Already read for the outline. Opening it at once is
                    // quicker, and opens exactly what was outlined rather
                    // than a second reading that might differ.
                    Open(block, pointer);
                }
                else
                {
                    _ = DetectAndActivateAsync(x, y);
                }
                break;

            case AppMode.Active when _monitor is { } current:
                // The same area whose clicks are kept from the page.
                var panel = ClickCapture.PanelRegion(_state.OverlayRegion);
                Apply(panel.Contains(current.ToLocal(x, y))
                    ? Reading.AdvanceToNextLine(_state)
                    : Reading.Deactivate(_state));
                break;
        }
    }

    /// <param name="isPlain">False when Alt, Win or Shift was down with the key.</param>
    public void HandleKeyDown(int virtualKey, bool isPlain = true)
    {
        // A key pressed while Ctrl is held makes this a shortcut (Ctrl+C),
        // not a selection: drop the preview for the rest of this press.
        if (_state.Mode == AppMode.Selecting) _hoverPreview.Cancel();
        if (!isPlain) return;

        // Escape cancels a slow detection as well as an open session.
        if (virtualKey == NativeMethods.VK_ESCAPE && _state.Mode == AppMode.Detecting)
        {
            Apply(Reading.Deactivate(_state));
            return;
        }
        if (_state.Mode != AppMode.Active) return;

        switch (virtualKey)
        {
            case NativeMethods.VK_DOWN:
                Apply(Reading.AdvanceToNextLine(_state));
                break;
            case NativeMethods.VK_UP:
                Apply(Reading.AdvanceToPreviousLine(_state));
                break;
            case NativeMethods.VK_ESCAPE:
                Apply(Reading.Deactivate(_state));
                break;
        }
    }

    private void HandleWheel(int x, int y)
    {
        if (_state.Mode == AppMode.Selecting) _hoverPreview.ContentMoved(x, y);
    }

    private async Task DetectAndActivateAsync(int x, int y)
    {
        var generation = _state.DetectionGeneration;
        try
        {
            var detection = await ReadScreenAsync(x, y);

            // Recognition takes long enough for the user to press Escape or
            // click again. A result that arrives after that must not open.
            if (_state.DetectionGeneration != generation || _state.Mode != AppMode.Detecting) return;

            _monitor = detection.Monitor;
            var pointer = detection.Monitor.ToLocal(x, y);
            if (BlockFinder.FindBlock(pointer, detection.Blocks) is { } block)
            {
                Open(block, pointer);
            }
            else
            {
                // Back to idle, not just hidden: detecting keeps Escape and
                // the arrows, so leaving it set would hold on to them.
                Log.Info("No text found near the click");
                Apply(Reading.Deactivate(_state));
            }
        }
        catch (Exception ex)
        {
            Log.Error("Reading the screen failed", ex);
            if (_state.DetectionGeneration == generation) Apply(Reading.Deactivate(_state));
        }
    }

    /// <summary>Open a session on a paragraph, with the slit on the line at the pointer.</summary>
    private void Open(TextBlock block, PointD pointer)
    {
        Apply(Reading.Activate(_state, block));
        Apply(Reading.UpdateActiveLine(_state, pointer.Y));
    }

    /// <summary>The paragraph the preview has outlined under a screen pixel, if any.</summary>
    private TextBlock? OutlinedBlockAt(int x, int y) =>
        _monitor is { } previewed && previewed == MonitorContext.FromPoint(x, y)
            ? Reading.PreviewedBlock(_state, previewed.ToLocal(x, y))
            : null;

    // MARK: Hover preview

    bool IHoverPreviewHost.IsSelecting => _state.Mode == AppMode.Selecting;

    bool IHoverPreviewHost.IsHoverPreviewEnabled => _settings.Current.HoverPreviewEnabled;

    Task<DetectionResult> IHoverPreviewHost.ScanAsync(int x, int y) => ReadScreenAsync(x, y);

    /// <summary>
    /// Find the paragraphs around a screen pixel. The overlay is kept out of
    /// the picture while the screen is read, or the loading bubble on the
    /// clicked word would be read as part of the page.
    /// </summary>
    private async Task<DetectionResult> ReadScreenAsync(int x, int y)
    {
        using var hidden = await _overlay.HideFromCaptureAsync();
        return await _detector.DetectAsync(x, y, _settings.Current.ParagraphBreakSensitivity);
    }

    void IHoverPreviewHost.ShowPreview(DetectionResult scan, int x, int y)
    {
        _monitor = scan.Monitor;
        Apply(Reading.ShowPreview(_state, scan.Blocks, scan.Monitor.ToLocal(x, y)));
    }

    void IHoverPreviewHost.UpdatePreview(int x, int y)
    {
        if (_monitor is { } monitor) Apply(Reading.UpdatePreview(_state, monitor.ToLocal(x, y)));
    }

    void IHoverPreviewHost.ClearPreview() => Apply(Reading.ClearPreview(_state));

    // MARK: State to screen

    /// <summary>Take a new state and bring the overlay and the hooks in line with it.</summary>
    private void Apply(ReadingState next)
    {
        var previous = _state;
        if (ReferenceEquals(previous, next)) return;
        _state = next;

        UpdateInputCapture(next);
        try
        {
            Draw(previous, next);
        }
        catch (Exception ex)
        {
            // A session nobody can see must not go on keeping keys and
            // clicks from the page. Close it, without drawing again.
            Log.Error("The overlay could not be drawn; the session was closed", ex);
            _hoverPreview.Abandon();
            _state = Reading.Deactivate(next);
            UpdateInputCapture(_state);
        }
    }

    private void UpdateInputCapture(ReadingState state)
    {
        _keepsSessionKeys = state.Mode is AppMode.Active or AppMode.Detecting;

        // Clicks arrive in screen pixels, so the panel is kept in them too.
        var panel = ClickCapture.RegionFor(state.Mode == AppMode.Active, state.OverlayRegion);
        var onScreen = panel is { } region && _monitor is { } monitor ? monitor.ToScreen(region) : (RectD?)null;
        lock (_gate)
        {
            _clickCapture = _clickCapture.WithRegion(onScreen);
        }
    }

    private void Draw(ReadingState previous, ReadingState next)
    {
        var view = _overlay.View;

        if (next.Mode != previous.Mode)
        {
            switch (next.Mode)
            {
                case AppMode.Detecting:
                    view.ShowLoading(next.ClickPoint);
                    break;
                case AppMode.Active:
                    view.OpenPanel(SlitGeometry.PanelRect(next.OverlayRegion), SlitRect(next));
                    break;
                default:
                    view.ClearSession();
                    break;
            }
        }
        else if (next.Mode == AppMode.Active)
        {
            if (next.OverlayRegion != previous.OverlayRegion)
            {
                view.ResizePanel(SlitGeometry.PanelRect(next.OverlayRegion));
            }
            if (next.ActiveLineIndex != previous.ActiveLineIndex && SlitRect(next) is { } slit)
            {
                view.MoveSlit(slit);
            }
        }

        if (next.PreviewRect != previous.PreviewRect)
        {
            view.SetPreview(next.PreviewRect is { } preview ? SlitGeometry.PanelRect(preview) : null);
        }

        // An outlined paragraph and an open session are for screen sharing
        // and remote desktop to show as well. The loading bubble is not: the
        // screen is read while it is up, and it sits on the clicked word.
        _overlay.SetSharedWithCaptures(next.Mode == AppMode.Active || next.PreviewRect is not null);

        // The overlay window is on screen only while it has something to draw.
        var hasContent = next.Mode is AppMode.Detecting or AppMode.Active || next.PreviewRect is not null;
        if (hasContent && _monitor is { } monitor)
        {
            _overlay.ShowOn(monitor);
        }
        else
        {
            _overlay.HideOverlay();
        }
    }

    private RectD? SlitRect(ReadingState state) =>
        state.ActiveLineIndex is { } index && state.Lines.Count > 0
            ? SlitGeometry.VisibleRect(state.Lines, index, _settings.Current.VisibleLines)
            : null;

    private void OnSettingsChanged(AppSettings settings)
    {
        _overlay.View.ApplySettings(settings);
        // The number of visible lines changes the opening of an open session.
        if (_state.Mode == AppMode.Active && SlitRect(_state) is { } slit) _overlay.View.MoveSlit(slit);
    }
}
