namespace Slit.Core;

/// <summary>
/// Decides which mouse clicks Slit keeps for itself.
///
/// While a reading session is open, a click on the reading panel moves on a
/// line. If the click also reached the page beneath, it would start a text
/// selection there. So a press on the panel is kept, together with the
/// release that ends it.
///
/// A value with no shared state: each event produces the next value.
/// </summary>
public sealed record ClickCapture
{
    public enum Phase
    {
        Down,
        Dragged,
        Up,
    }

    /// <summary>How far beyond the text the reading panel reaches.</summary>
    public static readonly SizeD PanelMargin = new(20, 16);

    /// <summary>Area whose clicks are kept; null when no session is open.</summary>
    private RectD? Region { get; init; }

    /// <summary>The button went down on the panel and has not come up yet.</summary>
    private bool IsHoldingClick { get; init; }

    /// <summary>The panel for a session's text region, or null when not reading.</summary>
    public static RectD? RegionFor(bool isReading, RectD textRegion) =>
        isReading ? PanelRegion(textRegion) : null;

    public static RectD PanelRegion(RectD textRegion) =>
        textRegion.Inset(-PanelMargin.Width, -PanelMargin.Height);

    public ClickCapture WithRegion(RectD? region) => this with { Region = region };

    /// <summary>Whether Slit keeps this event from the page, and the state after it.</summary>
    public (bool KeepsEvent, ClickCapture Next) After(Phase phase, PointD point, bool modifierHeld)
    {
        switch (phase)
        {
            case Phase.Down:
                // A modifier-click adds a paragraph to the selection; leave it be.
                var keeps = !modifierHeld && Region is { } region && region.Contains(point);
                return (keeps, this with { IsHoldingClick = keeps });
            case Phase.Dragged:
                return (IsHoldingClick, this);
            default:
                // The release belongs with its press, wherever it lands and
                // whether or not the session is still open.
                return (IsHoldingClick, this with { IsHoldingClick = false });
        }
    }
}
