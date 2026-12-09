namespace Slit.Core.Tests;

/// <summary>
/// A new reading session opens the slit on the first line of the selection,
/// and keeps it there until the pointer is deliberately moved.
/// </summary>
public class ReadingTests
{
    private const double LineHeight = 20;
    private const double LineSpacing = 30;
    private const double Top = 100;
    private const int LineCount = 6;

    private static List<TextLine> MakeLines() =>
        Enumerable.Range(0, LineCount)
            .Select(index => new TextLine(
                $"Line {index}", new RectD(50, Top + index * LineSpacing, 400, LineHeight)))
            .ToList();

    private static double CenterY(int line) => Top + line * LineSpacing + LineHeight / 2;

    private static ReadingState Activated() =>
        Reading.Activate(ReadingState.Initial, new TextBlock(MakeLines()));

    [Fact]
    public void ActivatingAParagraphOpensTheSlitOnItsFirstLine()
    {
        var state = Activated();

        Assert.Equal(AppMode.Active, state.Mode);
        Assert.Equal(0, state.ActiveLineIndex);
    }

    [Fact]
    public void LinesGivenOutOfOrderStillStartAtTheTopmostOne()
    {
        var lines = MakeLines();
        var reversed = Enumerable.Reverse(lines).ToList();

        var state = Reading.Activate(ReadingState.Initial, new TextBlock(reversed));

        Assert.Equal(0, state.ActiveLineIndex);
        Assert.Equal(lines[0].Text, state.Lines[0].Text);
    }

    [Fact]
    public void TheOverlayRegionSpansEveryLine()
    {
        var state = Activated();

        Assert.Equal(
            new RectD(50, Top, 400, (LineCount - 1) * LineSpacing + LineHeight), state.OverlayRegion);
    }

    [Fact]
    public void ReactivatingTheSameParagraphStartsOverAtTheFirstLine()
    {
        var block = new TextBlock(MakeLines());
        var read = Reading.AdvanceToNextLine(
            Reading.AdvanceToNextLine(Reading.Activate(ReadingState.Initial, block)));
        Assert.Equal(2, read.ActiveLineIndex);

        var again = Reading.Activate(Reading.Deactivate(read), block);

        Assert.Equal(0, again.ActiveLineIndex);
    }

    [Fact]
    public void ThePointerRestingWhereItClickedDoesNotPullTheSlitAway()
    {
        var clickY = CenterY(4);

        var state = Reading.UpdateActiveLine(Activated(), clickY);
        state = Reading.UpdateActiveLine(state, clickY + 3);
        state = Reading.UpdateActiveLine(state, clickY - 4);

        Assert.Equal(0, state.ActiveLineIndex);
    }

    [Fact]
    public void MovingThePointerALinesHeightMakesTheSlitFollowItAgain()
    {
        var state = Reading.UpdateActiveLine(Activated(), CenterY(3));

        state = Reading.UpdateActiveLine(state, CenterY(4));
        Assert.Equal(4, state.ActiveLineIndex);

        // Once following has resumed, small moves track normally.
        state = Reading.UpdateActiveLine(state, CenterY(5));
        Assert.Equal(5, state.ActiveLineIndex);
    }

    [Fact]
    public void TheArrowKeysStepFromTheFirstLineAndStopAtTheEnds()
    {
        var state = Reading.AdvanceToNextLine(Activated());
        Assert.Equal(1, state.ActiveLineIndex);

        state = Reading.AdvanceToPreviousLine(Reading.AdvanceToPreviousLine(state));
        Assert.Equal(0, state.ActiveLineIndex);

        for (var step = 0; step < LineCount + 3; step++) state = Reading.AdvanceToNextLine(state);
        Assert.Equal(LineCount - 1, state.ActiveLineIndex);
    }

    [Fact]
    public void DeactivatingClearsTheSessionAndCancelsAnyDetection()
    {
        var detecting = Reading.BeginDetecting(
            Reading.BeginSelecting(ReadingState.Initial), new PointD(10, 10));

        var idle = Reading.Deactivate(detecting);

        Assert.Equal(AppMode.Idle, idle.Mode);
        Assert.Empty(idle.Lines);
        Assert.Null(idle.ActiveLineIndex);
        Assert.NotEqual(detecting.DetectionGeneration, idle.DetectionGeneration);
    }

    [Fact]
    public void SelectingOnlyStartsFromIdle()
    {
        var active = Activated();

        Assert.Same(active, Reading.BeginSelecting(active));
        Assert.Equal(AppMode.Selecting, Reading.BeginSelecting(ReadingState.Initial).Mode);
    }

    [Fact]
    public void ThePreviewOutlinesTheParagraphUnderThePointerWhileSelecting()
    {
        var block = new TextBlock(MakeLines());
        var selecting = Reading.BeginSelecting(ReadingState.Initial);

        var over = Reading.ShowPreview(selecting, [block], new PointD(100, CenterY(2)));
        var away = Reading.UpdatePreview(over, new PointD(2000, 2000));

        Assert.Equal(block.BoundingRect, over.PreviewRect);
        Assert.Null(away.PreviewRect);
    }

    [Fact]
    public void AClickEndsThePreview()
    {
        var block = new TextBlock(MakeLines());
        var previewing = Reading.ShowPreview(
            Reading.BeginSelecting(ReadingState.Initial), [block], new PointD(100, CenterY(2)));

        var detecting = Reading.BeginDetecting(previewing, new PointD(100, CenterY(2)));

        Assert.Null(detecting.PreviewRect);
        Assert.Equal(AppMode.Detecting, detecting.Mode);
    }

    [Fact]
    public void AClickOnTheOutlinedParagraphOpensThatParagraph()
    {
        var block = new TextBlock(MakeLines());
        var previewing = Reading.ShowPreview(
            Reading.BeginSelecting(ReadingState.Initial), [block], new PointD(100, CenterY(2)));

        Assert.Same(block, Reading.PreviewedBlock(previewing, new PointD(100, CenterY(4))));
    }

    [Fact]
    public void NothingIsPreviewedAwayFromTheTextOrBeforeAPreviewExists()
    {
        var block = new TextBlock(MakeLines());
        var selecting = Reading.BeginSelecting(ReadingState.Initial);
        var previewing = Reading.ShowPreview(selecting, [block], new PointD(100, CenterY(2)));

        Assert.Null(Reading.PreviewedBlock(selecting, new PointD(100, CenterY(2))));
        Assert.Null(Reading.PreviewedBlock(previewing, new PointD(2000, 2000)));
    }

    [Fact]
    public void AnOpenSessionHasNoPreviewedParagraph()
    {
        Assert.Null(Reading.PreviewedBlock(Activated(), new PointD(100, CenterY(2))));
    }
}
