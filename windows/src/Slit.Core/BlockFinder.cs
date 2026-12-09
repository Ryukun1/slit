namespace Slit.Core;

/// <summary>Decides which paragraph a click selects.</summary>
public static class BlockFinder
{
    /// <summary>
    /// Farthest a click may be from a paragraph and still select it. Beyond
    /// this the click was on empty space, and selecting some distant block
    /// would be a surprise.
    /// </summary>
    public const double MaxSnapDistance = 150;

    /// <summary>
    /// The block a click at <paramref name="point"/> selects, or null if the
    /// click is not on or near any text.
    /// </summary>
    public static TextBlock? FindBlock(PointD point, IReadOnlyList<TextBlock> blocks)
    {
        // A block that actually contains the point always wins: smallest
        // first, so a caption inside a larger region beats the region.
        var containing = blocks
            .Where(block => block.BoundingRect.Contains(point))
            .MinBy(block => block.BoundingRect.Width * block.BoundingRect.Height);
        if (containing is not null) return containing;

        var nearest = blocks.MinBy(block => block.BoundingRect.DistanceTo(point));
        return nearest is not null && nearest.BoundingRect.DistanceTo(point) <= MaxSnapDistance
            ? nearest
            : null;
    }

    public static IReadOnlyList<TextBlock> SortedByDistance(
        IEnumerable<TextBlock> blocks, PointD point) =>
        blocks.OrderBy(block => block.BoundingRect.DistanceTo(point)).ToList();
}
