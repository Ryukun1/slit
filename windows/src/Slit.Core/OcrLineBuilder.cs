namespace Slit.Core;

/// <summary>One recognised word and where it is, as the recogniser reports it.</summary>
public readonly record struct OcrWord(string Text, RectD Rect);

/// <summary>
/// Turns one recognised row of words into Slit's lines.
///
/// Windows' recogniser joins everything on one baseline into a single row,
/// so two columns side by side come back as one line with a wide hole in it.
/// A row is therefore split wherever the space between two words is far wider
/// than any word space, which gives the layout analysis separate lines to
/// find the gutter between.
/// </summary>
public static class OcrLineBuilder
{
    /// <summary>A space wider than this many line heights separates two lines.</summary>
    public const double SplitGapLineHeights = 2.0;

    public static IReadOnlyList<TextLine> Lines(IReadOnlyList<OcrWord> words)
    {
        var present = words.Where(word => word.Text.Trim().Length > 0).ToList();
        if (present.Count == 0) return [];

        var lineHeight = present.Max(word => word.Rect.Height);
        var maxGap = lineHeight * SplitGapLineHeights;

        var segments = new List<List<OcrWord>> { new() { present[0] } };
        foreach (var word in present.Skip(1))
        {
            var gap = word.Rect.MinX - segments[^1][^1].Rect.MaxX;
            if (gap > maxGap)
            {
                segments.Add([word]);
            }
            else
            {
                segments[^1].Add(word);
            }
        }

        return segments.Select(Line).ToList();
    }

    private static TextLine Line(IReadOnlyList<OcrWord> words) => new(
        string.Join(' ', words.Select(word => word.Text.Trim())),
        RectD.UnionAll(words.Select(word => word.Rect)),
        confidence: 1.0,
        revealStops: RevealStops(words));

    /// <summary>
    /// Where the opening stops after each reveal word but the last: the middle
    /// of the space before the next one. Punctuation standing alone belongs
    /// to the word before it, as in <see cref="WordSegmenter"/>.
    /// </summary>
    private static IReadOnlyList<double> RevealStops(IReadOnlyList<OcrWord> words)
    {
        var stops = new List<double>();
        for (var index = 1; index < words.Count; index++)
        {
            if (WordSegmenter.IsPunctuationOnly(words[index].Text.Trim())) continue;
            stops.Add((words[index - 1].Rect.MaxX + words[index].Rect.MinX) / 2);
        }
        return stops;
    }
}
