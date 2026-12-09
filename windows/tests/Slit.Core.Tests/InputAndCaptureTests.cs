namespace Slit.Core.Tests;

public class ControlKeysTests
{
    [Fact]
    public void EitherKeyDownCountsAsHeld()
    {
        Assert.False(default(ControlKeys).IsHeld);
        Assert.True(default(ControlKeys).After(isRightKey: false, isDown: true).IsHeld);
        Assert.True(default(ControlKeys).After(isRightKey: true, isDown: true).IsHeld);
    }

    [Fact]
    public void ReleasingOneKeyKeepsTheOtherHeld()
    {
        var both = default(ControlKeys)
            .After(isRightKey: false, isDown: true)
            .After(isRightKey: true, isDown: true);

        var leftReleased = both.After(isRightKey: false, isDown: false);

        Assert.True(leftReleased.IsHeld);
        Assert.False(leftReleased.After(isRightKey: true, isDown: false).IsHeld);
    }

    [Fact]
    public void AKeyWhoseReleaseWasNeverSeenIsDroppedOnceWindowsSaysItIsUp()
    {
        // Ctrl+Shift+Esc, Ctrl+Alt+Del and permission prompts take the
        // release away from Slit.
        var stuck = default(ControlKeys).After(isRightKey: false, isDown: true);

        Assert.False(stuck.ConfirmedBy(anyControlDown: false).IsHeld);
    }

    [Fact]
    public void AKeyThatIsStillDownStaysHeld()
    {
        var held = default(ControlKeys).After(isRightKey: true, isDown: true);

        Assert.Equal(held, held.ConfirmedBy(anyControlDown: true));
    }

    [Fact]
    public void WindowsReportingCtrlDownNeverAddsAKey()
    {
        // AltGr makes Windows report a Ctrl that Slit ignores on purpose.
        Assert.False(default(ControlKeys).ConfirmedBy(anyControlDown: true).IsHeld);
    }
}

public class CaptureScalingTests
{
    private const int Unlimited = 100_000;

    [Fact]
    public void AStandardDensityScreenIsCapturedAtTwiceItsSize()
    {
        Assert.Equal(2.0, CaptureScaling.For(1920, 1080, monitorScale: 1.0, Unlimited), precision: 6);
    }

    [Fact]
    public void AHighDensityScreenIsNotEnlarged()
    {
        Assert.Equal(1.0, CaptureScaling.For(3024, 1900, monitorScale: 2.2, Unlimited), precision: 6);
    }

    [Fact]
    public void InBetweenDensitiesAreBroughtUpToTwiceStandard()
    {
        Assert.Equal(2.0 / 1.25, CaptureScaling.For(1600, 900, monitorScale: 1.25, Unlimited), precision: 6);
    }

    [Theory]
    [InlineData(2560, 1440, 1.0)]
    [InlineData(3840, 2160, 1.0)]
    [InlineData(3840, 2160, 1.5)]
    [InlineData(7680, 4320, 2.0)]
    public void ALargeCaptureStaysWithinThePixelBudget(int width, int height, double monitorScale)
    {
        var scale = CaptureScaling.For(width, height, monitorScale, Unlimited);

        var pixels = width * scale * (height * scale);
        Assert.True(pixels <= CaptureScaling.MaxPixels * 1.0001, $"{pixels} pixels");
        Assert.True(scale > 0);
    }

    [Fact]
    public void TheLongerSideNeverExceedsWhatTheRecogniserAccepts()
    {
        var scale = CaptureScaling.For(1000, 400, monitorScale: 1.0, maxImageDimension: 1500);

        Assert.Equal(1.5, scale, precision: 6);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(100, 0)]
    [InlineData(-5, 100)]
    public void AnEmptyRegionHasNoScale(int width, int height)
    {
        Assert.Equal(0, CaptureScaling.For(width, height, monitorScale: 1.0, Unlimited));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    public void ABrokenMonitorScaleIsTreatedAsStandardDensity(double monitorScale)
    {
        Assert.Equal(2.0, CaptureScaling.For(800, 600, monitorScale, Unlimited), precision: 6);
    }
}
