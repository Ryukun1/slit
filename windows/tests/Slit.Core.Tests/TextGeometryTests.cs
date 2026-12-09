namespace Slit.Core.Tests;

public class LineSnapperTests
{
    private static List<TextLine> Lines() =>
        Enumerable.Range(0, 4)
            .Select(index => new TextLine($"Line {index}", new RectD(0, 100 + index * 30, 300, 20)))
            .ToList();

    [Fact]
    public void ThePointerSnapsToTheNearestLine()
    {
        Assert.Equal(2, LineSnapper.NearestLineIndex(mouseY: 172, Lines()));
    }

    [Fact]
    public void APointerFarFromEveryLineSnapsToNone()
    {
        Assert.Null(LineSnapper.NearestLineIndex(mouseY: 600, Lines()));
        Assert.Null(LineSnapper.NearestLineIndex(mouseY: 100, []));
    }

    [Fact]
    public void RestingBetweenTwoLinesKeepsTheCurrentOne()
    {
        // 126 is a hair closer to line 1 (centre 140) than to line 0 (110).
        Assert.Equal(1, LineSnapper.NearestLineIndex(mouseY: 126, Lines()));
        Assert.Equal(0, LineSnapper.NearestLineIndex(mouseY: 126, Lines(), current: 0));
        Assert.Equal(1, LineSnapper.NearestLineIndex(mouseY: 134, Lines(), current: 0));
    }
}

public class WordSegmenterTests
{
    [Fact]
    public void WordsAreSplitAtWhitespace()
    {
        var words = WordSegmenter.Words("  hello   there world ");

        Assert.Equal(["hello", "there", "world"], words.Select(word => word.Text));
        Assert.Equal(2, words[0].Start);
        Assert.Equal(7, words[0].End);
    }

    [Fact]
    public void PunctuationStandingAloneJoinsTheWordBeforeIt()
    {
        var words = WordSegmenter.Words("hello , there world .");

        Assert.Equal(["hello ,", "there", "world ."], words.Select(word => word.Text));
    }

    [Fact]
    public void LeadingPunctuationIsItsOwnWord()
    {
        Assert.Equal(["-", "item"], WordSegmenter.Words("- item").Select(word => word.Text));
    }

    [Fact]
    public void EveryLineCountsAtLeastOneWord()
    {
        Assert.Equal(1, WordSegmenter.Count(""));
        Assert.Equal(3, WordSegmenter.Count("one two three"));
    }
}

public class BlockFinderTests
{
    private static TextBlock Block(double x, double y, double width, double height) =>
        new([new TextLine("Some text", new RectD(x, y, width, height))]);

    [Fact]
    public void ABlockContainingTheClickWinsSmallestFirst()
    {
        var region = Block(0, 0, 500, 500);
        var caption = Block(100, 100, 100, 20);

        Assert.Same(caption, BlockFinder.FindBlock(new PointD(150, 110), [region, caption]));
    }

    [Fact]
    public void AClickBesideABlockSelectsTheNearestOne()
    {
        var near = Block(100, 100, 200, 20);
        var far = Block(100, 600, 200, 20);

        Assert.Same(near, BlockFinder.FindBlock(new PointD(50, 150), [far, near]));
    }

    [Fact]
    public void AClickOnEmptySpaceSelectsNothing()
    {
        var block = Block(100, 100, 200, 20);

        Assert.Null(BlockFinder.FindBlock(new PointD(100, 100 + 20 + BlockFinder.MaxSnapDistance + 1), [block]));
        Assert.Null(BlockFinder.FindBlock(new PointD(0, 0), []));
    }

    [Fact]
    public void BlocksSortNearestFirst()
    {
        var near = Block(100, 100, 200, 20);
        var far = Block(100, 600, 200, 20);

        Assert.Equal([near, far], BlockFinder.SortedByDistance([far, near], new PointD(150, 90)));
    }
}

public class TextLineTests
{
    [Fact]
    public void OrdinaryProseIsReliable()
    {
        Assert.True(new TextLine("The quick brown fox, said María.", default).IsReliableText);
    }

    [Fact]
    public void MathsSymbolsAndLowConfidenceAreNot()
    {
        Assert.False(new TextLine("∑ ∫ ≈ ± → ⊂ x", default).IsReliableText);
        Assert.False(new TextLine("plain words", default, confidence: 0.3).IsReliableText);
        Assert.False(new TextLine("   ", default).IsReliableText);
    }

    [Fact]
    public void TheSameLineFromAnotherPassIsRecognisedByPosition()
    {
        var line = new TextLine("First pass", new RectD(100, 100, 300, 20));

        Assert.True(line.IsSameLine(new TextLine("Second pass", new RectD(102, 101, 298, 20))));
        Assert.False(line.IsSameLine(new TextLine("Next line", new RectD(100, 130, 300, 20))));
    }
}

public class OcrLineBuilderTests
{
    private static OcrWord Word(string text, double x, double width) =>
        new(text, new RectD(x, 100, width, 16));

    [Fact]
    public void WordsOnARowBecomeOneLine()
    {
        var line = Assert.Single(OcrLineBuilder.Lines(
            [Word("Hello", 10, 40), Word("there", 56, 38), Word("world", 100, 42)]));

        Assert.Equal("Hello there world", line.Text);
        Assert.Equal(new RectD(10, 100, 132, 16), line.Rect);
    }

    [Fact]
    public void ARowIsSplitWhereTheSpaceIsFarWiderThanAWordSpace()
    {
        var lines = OcrLineBuilder.Lines(
            [Word("Left", 10, 40), Word("column", 56, 50), Word("Right", 400, 40), Word("column", 446, 50)]);

        Assert.Equal(["Left column", "Right column"], lines.Select(line => line.Text));
        Assert.Equal(400, lines[1].Rect.MinX);
    }

    [Fact]
    public void TheOpeningStopsInTheMiddleOfEachWordSpace()
    {
        var line = Assert.Single(OcrLineBuilder.Lines(
            [Word("Hello", 10, 40), Word("there", 56, 38), Word("world", 100, 42)]));

        Assert.Equal([53, 97], line.RevealStops);
        Assert.Equal(WordSegmenter.Count(line.Text) - 1, line.RevealStops.Count);
    }

    [Fact]
    public void PunctuationStandingAloneGetsNoStopOfItsOwn()
    {
        var line = Assert.Single(OcrLineBuilder.Lines(
            [Word("Hello", 10, 40), Word(",", 52, 4), Word("world", 64, 42)]));

        Assert.Equal([60], line.RevealStops);
        Assert.Equal(WordSegmenter.Count(line.Text) - 1, line.RevealStops.Count);
    }

    [Fact]
    public void EmptyWordsAreIgnored()
    {
        Assert.Empty(OcrLineBuilder.Lines([]));
        Assert.Empty(OcrLineBuilder.Lines([Word("  ", 10, 4)]));
    }
}
