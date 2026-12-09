namespace Slit.Core.Tests;

/// <summary>Lines on a page are grouped into the paragraphs a click selects.</summary>
public class LayoutAnalyzerTests
{
    private const double LineHeight = 18;
    private const double LineSpacing = 24;

    /// <summary>A run of evenly spaced lines starting at <paramref name="top"/>.</summary>
    private static List<TextLine> Paragraph(
        double left, double top, int count, double width = 400, string label = "Line") =>
        Enumerable.Range(0, count)
            .Select(index => new TextLine(
                $"{label} {index} of some text",
                new RectD(left, top + index * LineSpacing, width, LineHeight)))
            .ToList();

    [Fact]
    public void EvenlySpacedLinesAreOneParagraph()
    {
        var blocks = LayoutAnalyzer.Paragraphs(Paragraph(50, 100, count: 6));

        var block = Assert.Single(blocks);
        Assert.Equal(6, block.Lines.Count);
    }

    [Fact]
    public void ABlankLineSeparatesTwoParagraphs()
    {
        var first = Paragraph(50, 100, count: 4, label: "First");
        var second = Paragraph(50, 100 + 4 * LineSpacing + 30, count: 5, label: "Second");

        var blocks = LayoutAnalyzer.Paragraphs([.. first, .. second]);

        Assert.Equal(2, blocks.Count);
        Assert.Equal(4, blocks[0].Lines.Count);
        Assert.Equal(5, blocks[1].Lines.Count);
        Assert.All(blocks[0].Lines, line => Assert.StartsWith("First", line.Text));
    }

    [Fact]
    public void TwoColumnsAreSplitAtTheGutter()
    {
        var left = Paragraph(50, 100, count: 5, width: 300, label: "Left");
        var right = Paragraph(420, 100, count: 5, width: 300, label: "Right");

        var blocks = LayoutAnalyzer.Paragraphs([.. left, .. right]);

        Assert.Equal(2, blocks.Count);
        Assert.All(blocks, block => Assert.Equal(5, block.Lines.Count));
        Assert.All(blocks[0].Lines, line => Assert.StartsWith("Left", line.Text));
        Assert.All(blocks[1].Lines, line => Assert.StartsWith("Right", line.Text));
    }

    [Fact]
    public void LinesComeBackTopToBottomWhateverOrderTheyArrivedIn()
    {
        var lines = Paragraph(50, 100, count: 5);
        lines.Reverse();

        var block = Assert.Single(LayoutAnalyzer.Paragraphs(lines));

        var tops = block.Lines.Select(line => line.Rect.MinY).ToList();
        Assert.Equal(tops.OrderBy(top => top), tops);
    }

    [Fact]
    public void LinesInTheToolbarStripAreDropped()
    {
        var toolbar = new TextLine("File Edit View", new RectD(50, 20, 200, LineHeight));
        var body = Paragraph(50, 200, count: 4);
        var band = new RectD(0, 0, 1000, 90);

        var blocks = LayoutAnalyzer.Paragraphs(
            [toolbar, .. body], new LayoutAnalyzer.Options(ChromeBand: band));

        var block = Assert.Single(blocks);
        Assert.DoesNotContain(block.Lines, line => line.Text == toolbar.Text);
    }

    [Fact]
    public void SingleCharacterLabelsAreDroppedOnABusyPage()
    {
        var label = new TextLine("x", new RectD(50, 100 + 4 * LineSpacing, 10, LineHeight));

        var blocks = LayoutAnalyzer.Paragraphs([.. Paragraph(50, 100, count: 4), label]);

        Assert.DoesNotContain(blocks.SelectMany(block => block.Lines), line => line.Text == "x");
    }

    [Fact]
    public void AHigherSensitivityMergesParagraphsALowerOneKeepsApart()
    {
        var first = Paragraph(50, 100, count: 4);
        var second = Paragraph(50, 100 + 4 * LineSpacing + 14, count: 4);
        List<TextLine> page = [.. first, .. second];

        var split = LayoutAnalyzer.Paragraphs(page, new LayoutAnalyzer.Options(BreakSensitivity: 1.2));
        var merged = LayoutAnalyzer.Paragraphs(page, new LayoutAnalyzer.Options(BreakSensitivity: 5.0));

        Assert.Equal(2, split.Count);
        Assert.Single(merged);
    }

    [Fact]
    public void NoLinesGiveNoParagraphs()
    {
        Assert.Empty(LayoutAnalyzer.Paragraphs([]));
    }
}
