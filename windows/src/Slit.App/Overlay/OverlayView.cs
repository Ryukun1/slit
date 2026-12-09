using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Slit.Core;

namespace Slit.App.Overlay;

/// <summary>
/// Draws everything Slit puts on screen: the loading bubble where a click
/// landed, the outline of the paragraph a click would select, and the reading
/// panel that dims a paragraph around the slit's opening.
///
/// All positions are overlay coordinates. Movement is animated here, frame by
/// frame, with the same timings as the Mac app.
/// </summary>
internal sealed class OverlayView : FrameworkElement
{
    // The panel grows from the click point until it fits the paragraph: slow
    // enough to follow, with barely any bounce.
    private static readonly IAnimationCurve PanelGrow = new SpringCurve(Response: 0.55, DampingFraction: 0.88);
    private static readonly IAnimationCurve PanelResize = new SpringCurve(Response: 0.4, DampingFraction: 0.8);
    private static readonly IAnimationCurve LineChange = new SpringCurve(Response: 0.3, DampingFraction: 0.82);
    // Short next to the growth: the panel has to be clearly visible while it
    // is still small, or it would seem to fade in in place.
    private static readonly IAnimationCurve PanelFadeIn = new EaseOutCurve(0.15);
    private static readonly IAnimationCurve BubbleFadeIn = new EaseOutCurve(0.15);
    private static readonly IAnimationCurve BubbleFadeOut = new EaseOutCurve(0.22);
    private static readonly IAnimationCurve PreviewMove = new EaseOutCurve(0.16);

    private const double BubbleRestingSize = 28;
    private const double BubblePulsedSize = 50;
    private const double BubblePulseDelay = 0.15;
    private const double BubblePulseSeconds = 1.5;
    private const double Invisible = 0.001;

    private const double TintOpacity = 0.12;
    private const double TintedInnerLineOpacity = 0.55;
    /// <summary>Each edge line is one unit wide and sits wholly on its side of the edge.</summary>
    private const double EdgeLineOffset = 0.5;

    private const double PreviewFillOpacity = 0.10;
    private const double PreviewLineOpacity = 0.95;
    private const double PreviewLineWidth = 1.5;

    private static readonly Color Accent = Color.FromRgb(0xC9, 0xA9, 0x73);
    private static readonly Pen OuterEdgePen = FrozenPen(Color.FromArgb(Alpha(0.22), 0, 0, 0), 1);
    private static readonly Pen PlainInnerEdgePen = FrozenPen(Color.FromArgb(Alpha(0.32), 255, 255, 255), 1);
    private static readonly Pen PanelBorderPen = FrozenPen(
        new LinearGradientBrush(
            Color.FromArgb(Alpha(0.40), 255, 255, 255), Color.FromArgb(Alpha(0.18), 255, 255, 255), 90), 1);
    private static readonly Pen BubbleBorderPen = FrozenPen(
        new LinearGradientBrush(
            Color.FromArgb(Alpha(0.40), 0, 0, 0), Color.FromArgb(Alpha(0.15), 0, 0, 0), 90), 1.5);
    private static readonly Brush PreviewFill = FrozenBrush(Color.FromArgb(Alpha(PreviewFillOpacity), Accent.R, Accent.G, Accent.B));
    private static readonly Pen PreviewPen = FrozenPen(
        Color.FromArgb(Alpha(PreviewLineOpacity), Accent.R, Accent.G, Accent.B), PreviewLineWidth);

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private bool _isTicking;

    private double _dimOpacity = 0.45;
    private bool _showsOutline = true;
    private Color? _tint;

    private bool _bubbleShown;
    private bool _bubblePulsing;
    private PointD _bubbleCenter;
    private double _bubbleStart;
    private double _bubbleFrozenSize = BubbleRestingSize;
    private AnimatedScalar _bubbleOpacity = AnimatedScalar.At(0);

    private AnimatedRect _preview = AnimatedRect.At(default);
    private AnimatedScalar _previewOpacity = AnimatedScalar.At(0);

    private bool _panelOpen;
    private bool _hasSlit;
    private AnimatedRect _panel = AnimatedRect.At(default);
    private AnimatedScalar _panelRadius = AnimatedScalar.At(SlitGeometry.PanelCornerRadius);
    private AnimatedScalar _panelOpacity = AnimatedScalar.At(0);
    private AnimatedRect _slit = AnimatedRect.At(default);

    private double Now => _clock.Elapsed.TotalSeconds;

    /// <summary>Take the look of the panel from the user's settings.</summary>
    public void ApplySettings(AppSettings settings)
    {
        _dimOpacity = settings.DimOpacity;
        _showsOutline = settings.SlitOutlineEnabled;
        _tint = settings.HighlightColorEnabled
            ? Color.FromRgb(
                Channel(settings.HighlightColorR), Channel(settings.HighlightColorG), Channel(settings.HighlightColorB))
            : null;
        Redraw();
    }

    /// <summary>A click landed: show the bubble there while the text is read.</summary>
    public void ShowLoading(PointD click)
    {
        var now = Now;
        _panelOpen = false;
        _hasSlit = false;
        _bubbleCenter = click;
        _bubbleStart = now;
        _bubbleShown = true;
        _bubblePulsing = true;
        _bubbleOpacity = new AnimatedScalar(0, 1, now, BubbleFadeIn);
        Redraw();
    }

    /// <summary>
    /// The text has been read: grow the panel out of the bubble until it
    /// frames the paragraph, with the slit travelling out to its line.
    /// </summary>
    public void OpenPanel(RectD panel, RectD? slit)
    {
        var now = Now;
        var bubble = SlitGeometry.BubbleRect(_bubbleCenter);

        // Hand off from the bubble to the panel in one motion: the bubble
        // fades as the panel takes its place, rather than clearing first.
        _bubbleFrozenSize = BubbleSize(now);
        _bubblePulsing = false;
        _bubbleOpacity = _bubbleOpacity.Retarget(0, now, BubbleFadeOut);

        _panel = new AnimatedRect(bubble, panel, now, PanelGrow);
        _panelRadius = new AnimatedScalar(bubble.Width / 2, SlitGeometry.PanelCornerRadius, now, PanelGrow);
        _panelOpacity = new AnimatedScalar(0, 1, now, PanelFadeIn);
        _panelOpen = true;

        _hasSlit = slit is not null;
        if (slit is { } target)
        {
            _slit = new AnimatedRect(SlitGeometry.SeedRect(bubble, target.Height), target, now, PanelGrow);
        }
        Redraw();
    }

    /// <summary>The reader moved to another line.</summary>
    public void MoveSlit(RectD target)
    {
        if (!_panelOpen) return;
        _slit = _hasSlit ? _slit.Retarget(target, Now, LineChange) : AnimatedRect.At(target);
        _hasSlit = true;
        Redraw();
    }

    /// <summary>The selection grew or shrank.</summary>
    public void ResizePanel(RectD panel)
    {
        if (!_panelOpen) return;
        _panel = _panel.Retarget(panel, Now, PanelResize);
        Redraw();
    }

    /// <summary>The session ended: the bubble and the panel go at once.</summary>
    public void ClearSession()
    {
        _panelOpen = false;
        _hasSlit = false;
        _bubbleShown = false;
        _bubblePulsing = false;
        _bubbleOpacity = AnimatedScalar.At(0);
        Redraw();
    }

    /// <summary>
    /// Outline the paragraph a click would select, or pass null for none.
    /// Sliding between paragraphs glides the outline; it fades when there is
    /// nothing to select.
    /// </summary>
    public void SetPreview(RectD? frame)
    {
        var now = Now;
        var isShowing = _previewOpacity.To > 0;
        if (frame is { } target)
        {
            _preview = isShowing ? _preview.Retarget(target, now, PreviewMove) : AnimatedRect.At(target);
            _previewOpacity = _previewOpacity.Retarget(1, now, PreviewMove);
        }
        else
        {
            _previewOpacity = _previewOpacity.Retarget(0, now, PreviewMove);
        }
        Redraw();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        var now = Now;
        DrawPreview(drawing, now);
        DrawBubble(drawing, now);
        DrawPanel(drawing, now);
    }

    private void DrawPreview(DrawingContext drawing, double now)
    {
        var opacity = _previewOpacity.Value(now);
        if (opacity <= Invisible) return;

        var frame = ToRect(_preview.Value(now));
        var radius = SlitGeometry.PanelCornerRadius;
        drawing.PushOpacity(opacity);
        drawing.DrawRoundedRectangle(PreviewFill, null, frame, radius, radius);
        // The accent colour reads on both white and dark pages, where a plain
        // white or black line disappears on one of them.
        var inner = Rect.Inflate(frame, -PreviewLineWidth / 2, -PreviewLineWidth / 2);
        drawing.DrawRoundedRectangle(null, PreviewPen, inner, radius, radius);
        // A dark hairline outside keeps the edge crisp on mid-tone pages.
        var outer = Rect.Inflate(frame, EdgeLineOffset, EdgeLineOffset);
        drawing.DrawRoundedRectangle(null, OuterEdgePen, outer, radius + 1, radius + 1);
        drawing.Pop();
    }

    private void DrawBubble(DrawingContext drawing, double now)
    {
        if (!_bubbleShown) return;
        var opacity = _bubbleOpacity.Value(now);
        if (opacity <= Invisible) return;

        var radius = BubbleSize(now) / 2;
        var center = new Point(_bubbleCenter.X, _bubbleCenter.Y);
        drawing.PushOpacity(opacity);
        drawing.DrawEllipse(DimBrush(), null, center, radius, radius);
        drawing.DrawEllipse(null, BubbleBorderPen, center, radius - 0.75, radius - 0.75);
        drawing.Pop();
    }

    private void DrawPanel(DrawingContext drawing, double now)
    {
        if (!_panelOpen) return;
        var opacity = _panelOpacity.Value(now);
        if (opacity <= Invisible) return;

        var panel = ToRect(_panel.Value(now));
        var panelRadius = FittingRadius(panel, _panelRadius.Value(now));
        var panelShape = new RectangleGeometry(panel, panelRadius, panelRadius);

        drawing.PushOpacity(opacity);
        if (_hasSlit)
        {
            var slit = ToRect(_slit.Value(now));
            var slitRadius = FittingRadius(slit, SlitGeometry.SlitCornerRadius);
            var opening = new RectangleGeometry(slit, slitRadius, slitRadius);
            drawing.DrawGeometry(
                DimBrush(), null, new CombinedGeometry(GeometryCombineMode.Exclude, panelShape, opening));
            DrawSlitDecoration(drawing, slit, slitRadius);
        }
        else
        {
            drawing.DrawGeometry(DimBrush(), null, panelShape);
        }
        // A defined edge on the panel: visible enough to bound it, dim enough
        // not to draw the eye away from the text.
        drawing.DrawRoundedRectangle(null, PanelBorderPen, panel, panelRadius, panelRadius);
        drawing.Pop();
    }

    /// <summary>Tint and edge lines over the opening.</summary>
    private void DrawSlitDecoration(DrawingContext drawing, Rect slit, double radius)
    {
        if (_tint is { } tint)
        {
            drawing.DrawRoundedRectangle(
                FrozenBrush(Color.FromArgb(Alpha(TintOpacity), tint.R, tint.G, tint.B)), null, slit, radius, radius);
        }
        if (!_showsOutline) return;

        // A soft dark line just outside the opening separates it from the
        // covered surround; a light line just inside defines the opening.
        // Together they read over light or dark pages.
        var outer = Rect.Inflate(slit, EdgeLineOffset, EdgeLineOffset);
        drawing.DrawRoundedRectangle(null, OuterEdgePen, outer, radius + EdgeLineOffset, radius + EdgeLineOffset);

        if (slit.Width <= EdgeLineOffset * 2 || slit.Height <= EdgeLineOffset * 2) return;
        var inner = Rect.Inflate(slit, -EdgeLineOffset, -EdgeLineOffset);
        var innerPen = _tint is { } tinted
            ? FrozenPen(Color.FromArgb(Alpha(TintedInnerLineOpacity), tinted.R, tinted.G, tinted.B), 1)
            : PlainInnerEdgePen;
        var innerRadius = Math.Max(0, radius - EdgeLineOffset);
        drawing.DrawRoundedRectangle(null, innerPen, inner, innerRadius, innerRadius);
    }

    /// <summary>The bubble breathes slowly between two sizes while the text is read.</summary>
    private double BubbleSize(double now)
    {
        if (!_bubblePulsing) return _bubbleFrozenSize;
        var elapsed = now - _bubbleStart - BubblePulseDelay;
        if (elapsed <= 0) return BubbleRestingSize;

        // Out and back, eased at both ends.
        var cycle = elapsed / BubblePulseSeconds % 2;
        var share = cycle <= 1 ? cycle : 2 - cycle;
        var eased = share * share * (3 - 2 * share);
        return BubbleRestingSize + (BubblePulsedSize - BubbleRestingSize) * eased;
    }

    private Brush DimBrush() => FrozenBrush(Color.FromArgb(Alpha(_dimOpacity), 0, 0, 0));

    // MARK: Frames

    /// <summary>Draw now, and keep drawing each frame while anything is moving.</summary>
    private void Redraw()
    {
        InvalidateVisual();
        if (_isTicking || !IsAnimating(Now)) return;
        _isTicking = true;
        CompositionTarget.Rendering += OnFrame;
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        InvalidateVisual();
        if (IsAnimating(Now)) return;
        _isTicking = false;
        CompositionTarget.Rendering -= OnFrame;
    }

    private bool IsAnimating(double now) =>
        (_bubbleShown && (_bubblePulsing || !_bubbleOpacity.IsSettled(now)))
        || !_previewOpacity.IsSettled(now)
        || (_previewOpacity.To > 0 && !_preview.IsSettled(now))
        || (_panelOpen && !(_panel.IsSettled(now) && _panelRadius.IsSettled(now)
            && _panelOpacity.IsSettled(now) && _slit.IsSettled(now)));

    // MARK: Helpers

    private static Rect ToRect(RectD rect) =>
        new(rect.X, rect.Y, Math.Max(0, rect.Width), Math.Max(0, rect.Height));

    /// <summary>A corner radius can use at most half of each side.</summary>
    private static double FittingRadius(Rect rect, double wanted) =>
        Math.Max(0, Math.Min(wanted, Math.Min(rect.Width, rect.Height) / 2));

    private static byte Alpha(double opacity) => Channel(opacity);

    private static byte Channel(double share) => (byte)Math.Round(Math.Clamp(share, 0, 1) * 255);

    private static Brush FrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen FrozenPen(Color color, double width) => FrozenPen(new SolidColorBrush(color), width);

    private static Pen FrozenPen(Brush brush, double width)
    {
        var pen = new Pen(brush, width);
        pen.Freeze();
        return pen;
    }
}
