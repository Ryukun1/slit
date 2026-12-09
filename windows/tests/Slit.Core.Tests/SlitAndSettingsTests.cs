using System.Text.Json;

namespace Slit.Core.Tests;

public class GeometryTests
{
    [Fact]
    public void UnionEnclosesBothRects()
    {
        Assert.Equal(
            new RectD(0, 0, 30, 40),
            new RectD(0, 10, 10, 10).Union(new RectD(20, 0, 10, 40)));
    }

    [Fact]
    public void RectsThatDoNotMeetHaveNoIntersection()
    {
        Assert.Null(new RectD(0, 0, 10, 10).Intersection(new RectD(20, 20, 5, 5)));
        Assert.Equal(
            new RectD(5, 5, 5, 5), new RectD(0, 0, 10, 10).Intersection(new RectD(5, 5, 20, 20)));
    }

    [Fact]
    public void DistanceIsZeroInsideAndMeasuredToTheNearestEdgeOutside()
    {
        var rect = new RectD(10, 10, 10, 10);

        Assert.Equal(0, rect.DistanceTo(new PointD(15, 15)));
        Assert.Equal(5, rect.DistanceTo(new PointD(25, 15)));
        Assert.Equal(5, rect.DistanceTo(new PointD(7, 6)));
    }

    [Fact]
    public void ANegativeInsetGrowsTheRect()
    {
        Assert.Equal(new RectD(-16, -12, 132, 44), new RectD(0, 0, 100, 20).Inset(-16, -12));
    }
}

public class SlitGeometryTests
{
    private static List<TextLine> Lines(params string[] texts) =>
        texts.Select((text, index) => new TextLine(text, new RectD(100, 100 + index * 30, 300, 20)))
            .ToList();

    [Fact]
    public void TheOpeningFramesItsLineWithALittleRoomAround()
    {
        var rect = SlitGeometry.VisibleRect(Lines("Tall letters", "MORE"), centerIndex: 1, visibleLines: 1);

        Assert.Equal(new RectD(92, 127, 316, 25), rect);
    }

    [Fact]
    public void ALineWithDescendersGetsLessRoomBelow()
    {
        var rect = SlitGeometry.VisibleRect(Lines("happy typing"), centerIndex: 0, visibleLines: 1);

        Assert.Equal(24, rect.Height);
    }

    [Fact]
    public void MoreVisibleLinesOpenTheNeighboursToo()
    {
        var lines = Lines("ONE", "TWO", "THREE", "FOUR");

        var middle = SlitGeometry.VisibleRect(lines, centerIndex: 1, visibleLines: 2);
        var first = SlitGeometry.VisibleRect(lines, centerIndex: 0, visibleLines: 2);

        Assert.Equal(97, middle.MinY);
        Assert.Equal(182, middle.MaxY);
        Assert.Equal(97, first.MinY);
        Assert.Equal(152, first.MaxY);
    }

    [Fact]
    public void ThePanelReachesBeyondTheText()
    {
        Assert.Equal(new RectD(84, 88, 332, 44), SlitGeometry.PanelRect(new RectD(100, 100, 300, 20)));
    }

    [Fact]
    public void TheSlitStartsAsASmallSquareInTheLoadingBubble()
    {
        var bubble = SlitGeometry.BubbleRect(new PointD(200, 300));

        Assert.Equal(new RectD(182, 282, 36, 36), bubble);
        Assert.Equal(new RectD(188, 288, 24, 24), SlitGeometry.SeedRect(bubble, targetHeight: 24));
        Assert.Equal(bubble, SlitGeometry.SeedRect(bubble, targetHeight: 80));
    }
}

public class AnimationTests
{
    [Fact]
    public void ASpringStartsAtRestAndArrives()
    {
        var spring = new SpringCurve(Response: 0.55, DampingFraction: 0.88);

        Assert.Equal(0, spring.Progress(0));
        Assert.Equal(1, spring.Progress(spring.Duration));
        Assert.InRange(spring.Progress(0.2), 0.3, 1.0);
        Assert.InRange(spring.Duration, 0.4, 1.0);
    }

    [Fact]
    public void ASpringNeverBouncesFarPastItsTarget()
    {
        var spring = new SpringCurve(Response: 0.3, DampingFraction: 0.82);

        var peak = Enumerable.Range(0, 200).Max(step => spring.Progress(step * 0.005));

        Assert.InRange(peak, 1.0, 1.05);
    }

    [Fact]
    public void EaseOutCoversMoreGroundEarly()
    {
        var ease = new EaseOutCurve(0.2);

        Assert.Equal(0, ease.Progress(0));
        Assert.Equal(1, ease.Progress(0.2));
        Assert.True(ease.Progress(0.1) > 0.5);
    }

    [Fact]
    public void ARetargetedRectSetsOffFromWhereItIs()
    {
        var curve = new EaseOutCurve(1);
        var moving = new AnimatedRect(new RectD(0, 0, 10, 10), new RectD(100, 0, 10, 10), 0, curve);
        var midway = moving.Value(0.5);

        var turned = moving.Retarget(new RectD(0, 50, 10, 10), now: 0.5, curve);

        Assert.Equal(midway, turned.Value(0.5));
        Assert.Equal(new RectD(0, 50, 10, 10), turned.Value(2));
        Assert.False(turned.IsSettled(1));
        Assert.True(turned.IsSettled(1.5));
        Assert.True(AnimatedRect.At(midway).IsSettled(0));
    }

    [Fact]
    public void AScalarBlendsBetweenItsEnds()
    {
        var fade = new AnimatedScalar(0, 1, StartTime: 1, new EaseOutCurve(0.5));

        Assert.Equal(0, fade.Value(1));
        Assert.Equal(1, fade.Value(1.5));
        Assert.Equal(0.25, AnimatedScalar.At(0.25).Value(9));
    }
}

public class SettingsTests
{
    [Fact]
    public void SettingsSurviveARoundTrip()
    {
        var settings = new AppSettings { DimOpacity = 0.7, VisibleLines = 3, HoverPreviewEnabled = false };

        Assert.Equal(settings, SettingsJson.Deserialize(SettingsJson.Serialize(settings)));
    }

    [Fact]
    public void MissingValuesFallBackToTheDefaults()
    {
        Assert.Equal(new AppSettings { VisibleLines = 2 }, SettingsJson.Deserialize("""{"visibleLines": 2}"""));
    }

    [Fact]
    public void OutOfRangeValuesAreBroughtBackIntoRange()
    {
        var settings = SettingsJson.Deserialize(
            """{"dimOpacity": 7, "visibleLines": 99, "paragraphBreakSensitivity": -3}""");

        Assert.Equal(AppSettings.MaxDimOpacity, settings.DimOpacity);
        Assert.Equal(AppSettings.MaxVisibleLines, settings.VisibleLines);
        Assert.Equal(AppSettings.MinBreakSensitivity, settings.ParagraphBreakSensitivity);
    }

    [Fact]
    public void TextThatIsNotSettingsIsRejected()
    {
        Assert.Throws<JsonException>(() => SettingsJson.Deserialize("not json"));
        Assert.Throws<JsonException>(() => SettingsJson.Deserialize("null"));
    }
}
