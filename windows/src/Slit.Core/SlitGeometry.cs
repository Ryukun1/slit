namespace Slit.Core;

/// <summary>Where the reading panel and the slit's opening sit.</summary>
public static class SlitGeometry
{
    /// <summary>
    /// How far the reading panel extends beyond the text it frames. The hover
    /// preview uses the same margin so its outline is where the panel opens.
    /// </summary>
    public static readonly SizeD PanelMargin = new(16, 12);

    public const double PanelCornerRadius = 12;
    public const double SlitCornerRadius = 6;

    /// <summary>Side of the loading bubble's frame, which the panel grows out of.</summary>
    public const double BubbleFrameSize = 36;

    private const double SlitSidePadding = 8;
    private const double SlitTopPadding = 3;
    private const double SlitBottomPadding = 2;
    private const double SlitBottomPaddingWithDescenders = 1;
    /// <summary>The slit stays this far inside the panel's sides.</summary>
    private const double SlitPanelInset = 2;
    private const string DescenderCharacters = "gjpqyQÇçĝĵŷ";

    /// <summary>The reading panel's frame for a text region.</summary>
    public static RectD PanelRect(RectD textRegion) =>
        textRegion.Inset(-PanelMargin.Width, -PanelMargin.Height);

    public static RectD BubbleRect(PointD click) => new(
        click.X - BubbleFrameSize / 2, click.Y - BubbleFrameSize / 2,
        BubbleFrameSize, BubbleFrameSize);

    /// <summary>
    /// Where the slit starts when a session opens: a small square centred on
    /// the loading bubble, so it grows out of the same point as the panel and
    /// travels to its line, instead of appearing on the line while the panel
    /// is still expanding from the click.
    /// </summary>
    public static RectD SeedRect(RectD bubble, double targetHeight)
    {
        var side = Math.Min(Math.Min(bubble.Width, bubble.Height), targetHeight);
        return new RectD(bubble.MidX - side / 2, bubble.MidY - side / 2, side, side);
    }

    /// <summary>
    /// The opening for the line at <paramref name="centerIndex"/>, together
    /// with the extra lines either side when more than one is visible.
    /// </summary>
    public static RectD VisibleRect(IReadOnlyList<TextLine> lines, int centerIndex, int visibleLines)
    {
        if (lines.Count == 0) return default;

        var center = Math.Clamp(centerIndex, 0, lines.Count - 1);
        var extra = Math.Max(1, visibleLines) - 1;
        var first = Math.Max(0, center - extra);
        var last = Math.Min(lines.Count - 1, center + extra);

        var text = RectD.UnionAll(
            Enumerable.Range(first, last - first + 1).Select(index => lines[index].Rect));

        // Descenders already reach below the baseline, so the line needs less
        // room under it.
        var hasDescenders = lines[last].Text.Any(character => DescenderCharacters.Contains(character));
        var bottomPadding = hasDescenders ? SlitBottomPaddingWithDescenders : SlitBottomPadding;

        var panelWidth = text.Width + PanelMargin.Width * 2;
        var width = Math.Min(
            text.Width + SlitSidePadding * 2, Math.Max(0, panelWidth - SlitPanelInset * 2));

        return new RectD(
            text.X - SlitSidePadding,
            text.Y - SlitTopPadding,
            width,
            text.Height + SlitTopPadding + bottomPadding);
    }
}
