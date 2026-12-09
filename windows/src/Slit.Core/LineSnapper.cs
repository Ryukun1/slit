namespace Slit.Core;

/// <summary>Finds the text line nearest to the pointer.</summary>
public static class LineSnapper
{
    /// <summary>
    /// How much closer (as a share of line height) another line must be
    /// before the slit leaves the current one.
    /// </summary>
    private const double HysteresisShare = 0.2;

    /// <summary>The pointer snaps only within this many average line heights.</summary>
    private const double SnapRangeLineHeights = 2.0;

    /// <summary>
    /// Index of the line whose vertical centre is closest to
    /// <paramref name="mouseY"/>, or null if there are no lines or the pointer
    /// is too far from all of them.
    ///
    /// Pass <paramref name="current"/> for hysteresis: the current line is
    /// kept until the pointer is clearly closer to another, so resting on the
    /// boundary between two lines does not flicker the slit between them.
    /// </summary>
    public static int? NearestLineIndex(double mouseY, IReadOnlyList<TextLine> lines, int? current = null)
    {
        if (lines.Count == 0) return null;

        var bestIndex = 0;
        var bestDistance = double.MaxValue;
        for (var index = 0; index < lines.Count; index++)
        {
            var distance = Math.Abs(mouseY - lines[index].Rect.MidY);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestIndex = index;
            }
        }

        var averageHeight = lines.Average(line => line.Rect.Height);
        if (bestDistance > averageHeight * SnapRangeLineHeights) return null;

        if (current is { } held && held != bestIndex && held >= 0 && held < lines.Count)
        {
            var heldDistance = Math.Abs(mouseY - lines[held].Rect.MidY);
            var margin = lines[held].Rect.Height * HysteresisShare;
            if (heldDistance - bestDistance < margin) return held;
        }

        return bestIndex;
    }
}
