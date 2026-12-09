namespace Slit.Core;

/// <summary>
/// Turns raw detected lines into paragraphs with a recursive XY-cut.
///
/// A region is split left/right wherever a vertical gutter runs through it;
/// failing that, it is split top/bottom wherever the vertical gap is clearly
/// larger than that region's own line spacing. A region that can be cut
/// neither way is one paragraph.
///
/// Pure, so it is safe on any thread and testable with synthetic rects.
/// </summary>
public static class LayoutAnalyzer
{
    /// <param name="BreakSensitivity">
    /// How many times the normal line gap a gap must be to break a paragraph.
    /// </param>
    /// <param name="ChromeBand">
    /// Toolbar strip of the target window. Lines whose centre falls inside it
    /// are treated as window chrome and dropped.
    /// </param>
    public sealed record Options(double BreakSensitivity = 1.8, RectD? ChromeBand = null);

    private const int MaxDepth = 12;
    /// <summary>A gutter must be at least this many line-heights wide (and <see cref="MinGutterWidth"/>).</summary>
    private const double GutterLineHeights = 1.2;
    private const double MinGutterWidth = 12;
    private const double HistogramBucket = 4;
    /// <summary>
    /// Gutter coverage allowed, as a share of the busiest X position, so a
    /// stray line bridging two columns does not hide the gutter.
    /// </summary>
    private const int GutterCoverageShare = 5;
    /// <summary>With fewer gaps than this there is nothing to take a median of.</summary>
    private const int MinGapsForMedian = 3;
    /// <summary>Prior for single-spaced text when a region is too small to measure.</summary>
    private const double PriorLineGapHeights = 0.6;
    /// <summary>No real line gap exceeds this many line-heights.</summary>
    private const double MaxLineGapHeights = 1.5;
    private const double GapFloorHeights = 0.3;
    private const int MinChromeFilterLineCount = 4;

    public static IReadOnlyList<TextBlock> Paragraphs(
        IReadOnlyList<TextLine> lines, Options? options = null)
    {
        var settings = options ?? new Options();
        var content = RemovingChrome(lines, settings.ChromeBand);
        if (content.Count == 0) return [];

        return Segment(content, settings.BreakSensitivity, depth: 0)
            .Select(group => new TextBlock(InReadingOrder(group, line => line.Rect)))
            .OrderBy(block => block.BoundingRect.MinY)
            .ThenBy(block => block.BoundingRect.MinX)
            .ToList();
    }

    /// <summary>Lines that survive the chrome filter.</summary>
    public static IReadOnlyList<TextLine> RemovingChrome(IReadOnlyList<TextLine> lines, RectD? band)
    {
        if (lines.Count < MinChromeFilterLineCount) return lines;
        return lines
            .Where(line => line.Text.Trim().Length >= 2)
            .Where(line => band is not { } strip || !strip.Contains(line.Rect.Center))
            .ToList();
    }

    private static List<IReadOnlyList<TextLine>> Segment(
        IReadOnlyList<TextLine> lines, double sensitivity, int depth)
    {
        if (lines.Count <= 1 || depth >= MaxDepth) return [lines];
        var lineHeight = Median(lines.Select(line => line.Rect.Height));

        var columns = SplitAtGutters(lines, lineHeight);
        if (columns.Count > 1)
        {
            return columns.SelectMany(column => Segment(column, sensitivity, depth + 1)).ToList();
        }

        var strips = SplitAtVerticalGaps(lines, lineHeight, sensitivity);
        if (strips.Count > 1)
        {
            return strips.SelectMany(strip => Segment(strip, sensitivity, depth + 1)).ToList();
        }

        return [lines];
    }

    /// <summary>Left/right split at vertical gutters, or the lines as one group.</summary>
    private static List<IReadOnlyList<TextLine>> SplitAtGutters(
        IReadOnlyList<TextLine> lines, double lineHeight)
    {
        var minX = lines.Min(line => line.Rect.MinX);
        var maxX = lines.Max(line => line.Rect.MaxX);
        var bucketCount = (int)((maxX - minX) / HistogramBucket) + 1;
        if (bucketCount <= 2) return [lines];

        var coverage = new int[bucketCount];
        foreach (var line in lines)
        {
            var first = Math.Max(0, (int)((line.Rect.MinX - minX) / HistogramBucket));
            var last = Math.Min(bucketCount - 1, (int)((line.Rect.MaxX - minX) / HistogramBucket));
            for (var index = first; index <= last; index++) coverage[index]++;
        }

        var threshold = Math.Max(1, coverage.Max() / GutterCoverageShare);
        var minRun = Math.Max(
            2, (int)(Math.Max(lineHeight * GutterLineHeights, MinGutterWidth) / HistogramBucket));

        // Runs of low coverage bounded by text on both sides. A run touching
        // either edge is a ragged margin, not a gutter.
        var cuts = new List<double>();
        int? runStart = null;
        for (var index = 0; index < coverage.Length; index++)
        {
            if (coverage[index] < threshold)
            {
                runStart ??= index;
            }
            else if (runStart is { } start)
            {
                if (start > 0 && index - start >= minRun)
                {
                    cuts.Add(minX + (start + index) / 2.0 * HistogramBucket);
                }
                runStart = null;
            }
        }
        if (cuts.Count == 0) return [lines];

        var columns = lines
            .GroupBy(line => cuts.Count(cut => line.Rect.MidX > cut))
            .OrderBy(group => group.Key)
            .Select(group => (IReadOnlyList<TextLine>)group.ToList())
            .ToList();
        return columns.Count > 1 ? columns : [lines];
    }

    /// <summary>Top/bottom split at gaps clearly larger than this region's line spacing.</summary>
    private static List<IReadOnlyList<TextLine>> SplitAtVerticalGaps(
        IReadOnlyList<TextLine> lines, double lineHeight, double sensitivity)
    {
        // Rows: lines that overlap vertically (two fragments of one row).
        var rows = new List<List<TextLine>>();
        var gaps = new List<double>();
        var rowBottom = double.NegativeInfinity;
        foreach (var line in lines.OrderBy(line => line.Rect.MinY))
        {
            if (rows.Count == 0 || line.Rect.MinY > rowBottom)
            {
                if (rows.Count > 0) gaps.Add(line.Rect.MinY - rowBottom);
                rows.Add([line]);
                rowBottom = line.Rect.MaxY;
            }
            else
            {
                rows[^1].Add(line);
                rowBottom = Math.Max(rowBottom, line.Rect.MaxY);
            }
        }
        if (rows.Count <= 1) return [lines];

        var breakGap = BreakThreshold(gaps, lineHeight, sensitivity);

        var strips = new List<List<TextLine>> { new(rows[0]) };
        for (var index = 1; index < rows.Count; index++)
        {
            if (gaps[index - 1] > breakGap)
            {
                strips.Add(new List<TextLine>(rows[index]));
            }
            else
            {
                strips[^1].AddRange(rows[index]);
            }
        }
        return strips.Select(strip => (IReadOnlyList<TextLine>)strip).ToList();
    }

    /// <summary>The gap above which two rows belong to different paragraphs.</summary>
    private static double BreakThreshold(IReadOnlyList<double> gaps, double lineHeight, double sensitivity)
    {
        // Body text dominates, so with enough rows the median gap is the line
        // gap. With too few, trust the smallest gap, but never beyond what
        // single-spaced text plausibly looks like.
        var measured = gaps.Count >= MinGapsForMedian
            ? Math.Min(Median(gaps), lineHeight * MaxLineGapHeights)
            : Math.Min(gaps.Count == 0 ? 0 : gaps.Min(), lineHeight * PriorLineGapHeights);
        return Math.Max(measured, lineHeight * GapFloorHeights) * sensitivity;
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.OrderBy(value => value).ToList();
        return sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
    }

    private static List<T> InReadingOrder<T>(IEnumerable<T> items, Func<T, RectD> rect) =>
        items.OrderBy(item => rect(item).MinY).ThenBy(item => rect(item).MinX).ToList();
}
