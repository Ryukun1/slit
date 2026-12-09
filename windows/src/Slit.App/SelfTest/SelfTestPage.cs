using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Slit.App.Platform;

namespace Slit.App.SelfTest;

/// <summary>
/// A plain page of sample text that Slit opens itself, so the self-test has
/// known text to read without looking at anything else on the desktop.
/// </summary>
internal sealed class SelfTestPage : Window
{
    private const double PageWidth = 900;
    private const double PageHeight = 560;
    private const double PageMargin = 44;
    private const double BodyFontSize = 16;
    private const double BodyLineHeight = 26;
    /// <summary>How far along a paragraph's first line the test clicks: inside a word.</summary>
    private const double TargetInset = 140;

    public const string FirstParagraph =
        "Reading on a screen is harder than it looks. Lines sit close together, and the eye "
        + "slips from one to the next without meaning to. A page that shows everything at once "
        + "asks the reader to do all of the work of ignoring most of it.";

    public const string SecondParagraph =
        "Slit covers the paragraph you choose and leaves a narrow opening on the line you are "
        + "reading. The opening follows the pointer from line to line, or moves when you press "
        + "the arrow keys, so only one line asks for attention at a time. Everything around it "
        + "stays where it was, a little darker, until you are done.";

    public const string ThirdParagraph =
        "Nothing is recorded or stored. The text under the pointer is read on this computer, "
        + "used to place the opening, and then forgotten.";

    private readonly TextBlock _first;
    private readonly TextBlock _second;

    public SelfTestPage()
    {
        Title = "Slit self-test";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Background = Brushes.White;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = 60;
        Top = 60;
        Width = PageWidth;
        Height = PageHeight;

        _first = Paragraph(FirstParagraph);
        _second = Paragraph(SecondParagraph);
        var page = new StackPanel { Margin = new Thickness(PageMargin) };
        page.Children.Add(new TextBlock
        {
            Text = "A quieter page",
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 28,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.Black,
            Margin = new Thickness(0, 0, 0, 34),
        });
        page.Children.Add(_first);
        page.Children.Add(_second);
        page.Children.Add(Paragraph(ThirdParagraph));
        Content = page;
    }

    /// <summary>A screen pixel on the first line of the first paragraph.</summary>
    public (int X, int Y) FirstParagraphTarget() => TargetOn(_first);

    /// <summary>A screen pixel on the first line of the second paragraph.</summary>
    public (int X, int Y) SecondParagraphTarget() => TargetOn(_second);

    private static (int X, int Y) TargetOn(TextBlock paragraph)
    {
        var point = paragraph.PointToScreen(new Point(TargetInset, BodyLineHeight / 2));
        return ((int)Math.Round(point.X), (int)Math.Round(point.Y));
    }

    /// <summary>The page's frame in real screen pixels.</summary>
    public RectPx BoundsOnScreen()
    {
        var topLeft = PointToScreen(new Point(0, 0));
        var bottomRight = PointToScreen(new Point(ActualWidth, ActualHeight));
        return new RectPx(
            (int)Math.Round(topLeft.X), (int)Math.Round(topLeft.Y),
            (int)Math.Round(bottomRight.X - topLeft.X), (int)Math.Round(bottomRight.Y - topLeft.Y));
    }

    private static TextBlock Paragraph(string text) => new()
    {
        Text = text,
        FontFamily = new FontFamily("Segoe UI"),
        FontSize = BodyFontSize,
        LineHeight = BodyLineHeight,
        LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
        TextWrapping = TextWrapping.Wrap,
        Foreground = Brushes.Black,
        Margin = new Thickness(0, 0, 0, 30),
    };
}
