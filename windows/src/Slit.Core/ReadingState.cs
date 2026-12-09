namespace Slit.Core;

/// <summary>What Slit is doing right now.</summary>
public enum AppMode
{
    /// <summary>Nothing happening; waiting for the modifier key.</summary>
    Idle,
    /// <summary>The modifier is held; waiting for a click on some text.</summary>
    Selecting,
    /// <summary>A click happened; text is being read off the screen.</summary>
    Detecting,
    /// <summary>The overlay is locked on a paragraph and dimming is on.</summary>
    Active,
}

/// <summary>
/// Everything a reading session knows. Immutable: each event produces the
/// next state through <see cref="Reading"/>.
/// </summary>
public sealed record ReadingState
{
    public static ReadingState Initial { get; } = new();

    public AppMode Mode { get; init; } = AppMode.Idle;

    /// <summary>The lines being read, top to bottom.</summary>
    public IReadOnlyList<TextLine> Lines { get; init; } = [];

    /// <summary>The line the slit is on.</summary>
    public int? ActiveLineIndex { get; init; }

    /// <summary>The area the lines span.</summary>
    public RectD OverlayRegion { get; init; }

    public PointD ClickPoint { get; init; }

    /// <summary>
    /// Bumped whenever a detection starts or the session ends. A detection
    /// that finishes late compares against it to learn it was cancelled or
    /// superseded, instead of opening a stale result.
    /// </summary>
    public int DetectionGeneration { get; init; }

    /// <summary>
    /// While the modifier is held: the area a click at the pointer would
    /// select, or null where a click would select nothing.
    /// </summary>
    public RectD? PreviewRect { get; init; }

    /// <summary>Paragraphs found for the preview.</summary>
    internal IReadOnlyList<TextBlock> PreviewBlocks { get; init; } = [];

    /// <summary>
    /// True just after activation: the slit sits on the first line and stays
    /// there until the pointer has clearly moved.
    /// </summary>
    internal bool IsHoldingStart { get; init; }

    /// <summary>Where the pointer was first seen after activation; null until then.</summary>
    internal double? HoldAnchorY { get; init; }
}

/// <summary>The transitions of a reading session. Every method is pure.</summary>
public static class Reading
{
    /// <summary>
    /// Smallest vertical pointer travel that resumes following, for selections
    /// whose lines are very short.
    /// </summary>
    private const double MinimumFollowResumeDistance = 8;

    /// <summary>The modifier went down.</summary>
    public static ReadingState BeginSelecting(ReadingState state) =>
        state.Mode != AppMode.Idle
            ? state
            : ClearPreview(state) with
            {
                Mode = AppMode.Selecting,
                Lines = [],
                ActiveLineIndex = null,
            };

    /// <summary>A click landed while selecting; reading the screen begins.</summary>
    public static ReadingState BeginDetecting(ReadingState state, PointD point) =>
        ClearPreview(state) with
        {
            ClickPoint = point,
            DetectionGeneration = state.DetectionGeneration + 1,
            Mode = AppMode.Detecting,
        };

    /// <summary>
    /// Open a session on a paragraph. The slit starts on its first line in
    /// every case: left unset until the pointer moved, a click beside the text
    /// would show a dimmed box with no opening.
    /// </summary>
    public static ReadingState Activate(ReadingState state, TextBlock block)
    {
        var lines = block.Lines.OrderBy(line => line.Rect.MinY).ToList();
        return state with
        {
            Mode = AppMode.Active,
            Lines = lines,
            OverlayRegion = RectD.UnionAll(lines.Select(line => line.Rect)),
            ActiveLineIndex = lines.Count == 0 ? null : 0,
            IsHoldingStart = true,
            HoldAnchorY = null,
        };
    }

    /// <summary>
    /// Move the slit to the line nearest the pointer. If no line is near, the
    /// current one is kept.
    ///
    /// Right after activation the pointer is still wherever the click landed,
    /// often lines away from the first one, so its next twitch would drag the
    /// slit straight off the start. Following resumes once the pointer has
    /// travelled about a line's height from that spot.
    /// </summary>
    public static ReadingState UpdateActiveLine(ReadingState state, double mouseY)
    {
        if (state.Mode != AppMode.Active || state.Lines.Count == 0) return state;

        var current = state;
        if (current.IsHoldingStart)
        {
            if (current.HoldAnchorY is not { } anchorY) return current with { HoldAnchorY = mouseY };
            if (Math.Abs(mouseY - anchorY) < FollowResumeDistance(current.Lines)) return current;
            current = current with { IsHoldingStart = false, HoldAnchorY = null };
        }

        var nearest = LineSnapper.NearestLineIndex(mouseY, current.Lines, current.ActiveLineIndex);
        return nearest is null || nearest == current.ActiveLineIndex
            ? current
            : current with { ActiveLineIndex = nearest };
    }

    /// <summary>Down arrow, or a click on the panel.</summary>
    public static ReadingState AdvanceToNextLine(ReadingState state)
    {
        if (state.Mode != AppMode.Active || state.Lines.Count == 0) return state;
        var next = state.ActiveLineIndex is { } current
            ? Math.Min(current + 1, state.Lines.Count - 1)
            : 0;
        return state with { ActiveLineIndex = next };
    }

    /// <summary>Up arrow.</summary>
    public static ReadingState AdvanceToPreviousLine(ReadingState state)
    {
        if (state.Mode != AppMode.Active || state.Lines.Count == 0) return state;
        var previous = state.ActiveLineIndex is { } current
            ? Math.Max(current - 1, 0)
            : state.Lines.Count - 1;
        return state with { ActiveLineIndex = previous };
    }

    /// <summary>End the session, or cancel a detection, and go back to idle.</summary>
    public static ReadingState Deactivate(ReadingState state) =>
        ReadingState.Initial with { DetectionGeneration = state.DetectionGeneration + 1 };

    /// <summary>Take freshly detected paragraphs and outline the one under the pointer.</summary>
    public static ReadingState ShowPreview(
        ReadingState state, IReadOnlyList<TextBlock> blocks, PointD pointer) =>
        UpdatePreview(state with { PreviewBlocks = blocks }, pointer);

    /// <summary>Re-aim the outline as the pointer moves.</summary>
    public static ReadingState UpdatePreview(ReadingState state, PointD pointer)
    {
        var target = PreviewTarget(state, pointer);
        return target == state.PreviewRect ? state : state with { PreviewRect = target };
    }

    public static ReadingState ClearPreview(ReadingState state) =>
        state.PreviewRect is null && state.PreviewBlocks.Count == 0
            ? state
            : state with { PreviewBlocks = [], PreviewRect = null };

    /// <summary>
    /// The paragraph the preview outlines for a pointer position, which is
    /// the one a click there opens. Null when nothing is outlined there.
    /// </summary>
    public static TextBlock? PreviewedBlock(ReadingState state, PointD pointer)
    {
        if (state.Mode != AppMode.Selecting) return null;
        var block = BlockFinder.FindBlock(pointer, state.PreviewBlocks);
        return block is null || block.Lines.Count == 0 ? null : block;
    }

    private static RectD? PreviewTarget(ReadingState state, PointD pointer) =>
        PreviewedBlock(state, pointer)?.BoundingRect;

    private static double FollowResumeDistance(IReadOnlyList<TextLine> lines) =>
        Math.Max(MinimumFollowResumeDistance, lines.Average(line => line.Rect.Height));
}
