namespace Slit.Core.Tests;

/// <summary>
/// While a reading session is open, clicks on the reading panel belong to
/// Slit and must not reach the page underneath, where they would select text.
/// </summary>
public class ClickCaptureTests
{
    private static readonly RectD Panel = new(100, 100, 400, 200);
    private static readonly PointD Inside = new(300, 200);
    private static readonly PointD Outside = new(700, 200);

    private static ClickCapture Session => new ClickCapture().WithRegion(Panel);

    [Fact]
    public void AClickOnThePanelIsKeptPressAndRelease()
    {
        var press = Session.After(ClickCapture.Phase.Down, Inside, modifierHeld: false);
        var release = press.Next.After(ClickCapture.Phase.Up, Inside, modifierHeld: false);

        Assert.True(press.KeepsEvent);
        Assert.True(release.KeepsEvent);
    }

    [Fact]
    public void MovingWhileTheButtonIsDownIsKeptToo()
    {
        var press = Session.After(ClickCapture.Phase.Down, Inside, modifierHeld: false);
        var drag = press.Next.After(ClickCapture.Phase.Dragged, Outside, modifierHeld: false);
        var release = drag.Next.After(ClickCapture.Phase.Up, Outside, modifierHeld: false);

        Assert.True(drag.KeepsEvent);
        Assert.True(release.KeepsEvent);
    }

    [Fact]
    public void AClickOutsideThePanelReachesThePageUntouched()
    {
        var press = Session.After(ClickCapture.Phase.Down, Outside, modifierHeld: false);
        var drag = press.Next.After(ClickCapture.Phase.Dragged, Inside, modifierHeld: false);
        var release = drag.Next.After(ClickCapture.Phase.Up, Inside, modifierHeld: false);

        Assert.False(press.KeepsEvent);
        Assert.False(drag.KeepsEvent);
        Assert.False(release.KeepsEvent);
    }

    [Fact]
    public void AModifierClickIsLeftAlone()
    {
        Assert.False(Session.After(ClickCapture.Phase.Down, Inside, modifierHeld: true).KeepsEvent);
    }

    [Fact]
    public void WithNoSessionOpenNothingIsKept()
    {
        var idle = new ClickCapture();

        Assert.False(idle.After(ClickCapture.Phase.Down, Inside, modifierHeld: false).KeepsEvent);
        Assert.False(idle.After(ClickCapture.Phase.Up, Inside, modifierHeld: false).KeepsEvent);
    }

    [Fact]
    public void AReleaseIsKeptIfItsPressWasEvenWhenTheSessionEndedInBetween()
    {
        var press = Session.After(ClickCapture.Phase.Down, Inside, modifierHeld: false);
        var ended = press.Next.WithRegion(null);

        Assert.True(ended.After(ClickCapture.Phase.Up, Inside, modifierHeld: false).KeepsEvent);
    }

    [Fact]
    public void AfterAKeptClickTheNextClickOutsidePassesAgain()
    {
        var press = Session.After(ClickCapture.Phase.Down, Inside, modifierHeld: false);
        var release = press.Next.After(ClickCapture.Phase.Up, Inside, modifierHeld: false);

        Assert.False(release.Next.After(ClickCapture.Phase.Dragged, Inside, modifierHeld: false).KeepsEvent);
        Assert.False(release.Next.After(ClickCapture.Phase.Down, Outside, modifierHeld: false).KeepsEvent);
    }

    [Fact]
    public void ThePanelIsTheTextPlusItsMarginAndOnlyWhileReading()
    {
        var text = new RectD(120, 116, 360, 168);

        Assert.Equal(Panel, ClickCapture.RegionFor(isReading: true, text));
        Assert.Null(ClickCapture.RegionFor(isReading: false, text));
    }
}
