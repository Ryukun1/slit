using System.Globalization;
using System.Text;

namespace Slit.Core;

/// <summary>One detected line of text and where it is on screen.</summary>
public sealed class TextLine
{
    private const double MinimumConfidence = 0.5;
    private const double MaxSpecialShare = 0.3;
    private const string AllowedPunctuation = ".,;:!?'-\"()";
    private const double SameLineOverlapShare = 0.5;

    public TextLine(
        string text, RectD rect, double confidence = 1.0, IReadOnlyList<double>? revealStops = null)
    {
        Text = text;
        Rect = rect;
        Confidence = confidence;
        RevealStops = revealStops ?? [];
        IsReliableText = CheckReliability(text, confidence);
    }

    public Guid Id { get; } = Guid.NewGuid();
    public string Text { get; }
    public RectD Rect { get; }

    /// <summary>0 to 1 from the recogniser; 1 when it reports none.</summary>
    public double Confidence { get; }

    /// <summary>
    /// Word-by-word reveal: the x where the opening stops after each word but
    /// the last, in the space before the next word. Aligned to
    /// <see cref="WordSegmenter.Words"/>; empty when there is no word geometry.
    /// </summary>
    public IReadOnlyList<double> RevealStops { get; }

    /// <summary>False when the line is likely maths, symbols or garbled.</summary>
    public bool IsReliableText { get; }

    /// <summary>
    /// True when <paramref name="other"/> is this same on-screen line from a
    /// different detection pass. Every pass makes new lines, so identity has
    /// to be geometric.
    /// </summary>
    public bool IsSameLine(TextLine other)
    {
        if (Rect.Intersection(other.Rect) is not { } overlap) return false;
        return overlap.Height >= Math.Min(Rect.Height, other.Rect.Height) * SameLineOverlapShare
            && overlap.Width >= Math.Min(Rect.Width, other.Rect.Width) * SameLineOverlapShare;
    }

    private static bool CheckReliability(string text, double confidence)
    {
        if (confidence < MinimumConfidence) return false;

        var trimmed = text.Trim();
        if (trimmed.Length == 0) return false;

        var total = 0;
        var special = 0;
        foreach (var rune in trimmed.EnumerateRunes())
        {
            total++;
            if (!IsOrdinary(rune)) special++;
        }
        return (double)special / total <= MaxSpecialShare;
    }

    private static bool IsOrdinary(Rune rune) =>
        Rune.IsLetterOrDigit(rune)
        || Rune.IsWhiteSpace(rune)
        || Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark
        || (rune.IsBmp && AllowedPunctuation.Contains((char)rune.Value));
}

/// <summary>A paragraph: the lines one click selects.</summary>
public sealed class TextBlock
{
    public TextBlock(IReadOnlyList<TextLine> lines)
    {
        Lines = lines;
        BoundingRect = RectD.UnionAll(lines.Select(line => line.Rect));
    }

    public Guid Id { get; } = Guid.NewGuid();
    public IReadOnlyList<TextLine> Lines { get; }

    /// <summary>Stored: it is read in every hit test and sort comparison.</summary>
    public RectD BoundingRect { get; }
}
