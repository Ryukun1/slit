using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Slit.App.Detection;
using Slit.App.Native;
using Slit.App.Overlay;
using Slit.App.Platform;
using Slit.App.Session;
using Slit.App.Settings;
using Slit.Core;

namespace Slit.App.SelfTest;

/// <summary>
/// <c>Slit.exe --selftest &lt;folder&gt;</c>: runs the real capture, text
/// recognition, layout and overlay against a page of sample text that Slit
/// opens itself, then writes a report and pictures of that page to the folder.
///
/// It checks the parts no unit test can: that this PC's screen can be read,
/// that the overlay lands on the text, that other programs capturing the
/// screen see the overlay, and that Slit's own reading does not. It
/// photographs only its own page, and installs no keyboard or mouse hooks.
/// </summary>
internal static class SelfTestRunner
{
    private const string ReportFile = "report.json";
    private const int MinimumLines = 3;
    /// <summary>Share of a paragraph's words that must be read, and how many extra are tolerated.</summary>
    private const double WordsRequired = 0.9;
    private const double WordsAllowed = 1.1;
    /// <summary>Two lines overlapping by more than this share of their height are on one row.</summary>
    private const double SameRowOverlap = 0.5;
    /// <summary>A dimmed spot of the white page is darker than this, and a clear one brighter.</summary>
    private const int DimmedBelow = 235;
    private const int ClearAbove = 245;
    /// <summary>How far inside the panel's left edge the spot is, and its size.</summary>
    private const double SpotInset = 3;
    private const double SpotSize = 3;

    private static readonly TimeSpan PageSettle = TimeSpan.FromMilliseconds(900);
    private static readonly TimeSpan PreviewWait = TimeSpan.FromMilliseconds(2000);
    private static readonly TimeSpan DetectionTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan AnimationSettle = TimeSpan.FromMilliseconds(1200);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    public static int Run(string outputDirectory)
    {
        Directory.CreateDirectory(outputDirectory);

        var exitCode = 1;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            exitCode = await RunStepsAsync(outputDirectory);
            app.Shutdown();
        };
        app.Run();
        return exitCode;
    }

    private static async Task<int> RunStepsAsync(string outputDirectory)
    {
        var report = new Dictionary<string, object?>();
        var passed = false;
        try
        {
            var detector = TextDetector.Create()
                ?? throw new InvalidOperationException("No text-recognition language is installed.");
            var settings = SettingsStore.InMemory(new AppSettings());
            var overlay = new OverlayWindow();
            var controller = new SessionController(overlay, detector, settings);

            var page = new SelfTestPage();
            page.Show();
            await Task.Delay(PageSettle);

            var bounds = page.BoundsOnScreen();
            var (x, y) = page.SecondParagraphTarget();
            var monitor = MonitorContext.FromPoint(x, y);
            report["language"] = detector.Language;
            report["monitorScale"] = monitor.Scale;
            report["monitorPixels"] = $"{monitor.Bounds.Width}x{monitor.Bounds.Height}";
            report["pagePixels"] = $"{bounds.Width}x{bounds.Height}";

            var outlinedPassed = await OutlineThenClickAsync(
                report, outputDirectory, controller, overlay, settings, monitor, bounds, x, y);
            var quickPassed = await ClickAtOnceAsync(report, controller, page);
            passed = outlinedPassed && quickPassed;

            page.Close();
            overlay.Close();
        }
        catch (Exception ex)
        {
            report["error"] = ex.ToString();
            Log.Error("The self-test failed", ex);
        }

        report["passed"] = passed;
        File.WriteAllText(
            Path.Combine(outputDirectory, ReportFile),
            JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
        return passed ? 0 : 1;
    }

    /// <summary>
    /// The unhurried way in: hold Ctrl until the paragraph is outlined, click,
    /// move down the lines, change the settings, press Escape.
    /// </summary>
    private static async Task<bool> OutlineThenClickAsync(
        Dictionary<string, object?> report, string outputDirectory, SessionController controller,
        OverlayWindow overlay, SettingsStore settings, MonitorContext monitor, RectPx bounds, int x, int y)
    {
        controller.HandleControl(isHeld: true, x, y);
        await Task.Delay(PreviewWait);
        var previewShown = controller.State.PreviewRect is not null;
        report["previewShown"] = previewShown;
        Save(bounds, Path.Combine(outputDirectory, "1-preview.png"));

        // The click opens the outlined paragraph on its first line, without
        // reading the screen again.
        report["openMilliseconds"] = await ClickAndWaitAsync(controller, x, y);
        await Task.Delay(AnimationSettle);
        Save(bounds, Path.Combine(outputDirectory, "2-first-line.png"));

        var opened = controller.State;
        report["modeAfterClick"] = opened.Mode.ToString();
        report["lineOnOpen"] = opened.ActiveLineIndex;
        report["lines"] = opened.Lines.Select(line => line.Text).ToList();
        report["lineRects"] = opened.Lines
            .Select(line => string.Create(
                CultureInfo.InvariantCulture,
                $"{line.Rect.X:F1},{line.Rect.Y:F1} {line.Rect.Width:F1}x{line.Rect.Height:F1}"))
            .ToList();
        var readCorrectly = ReadsAs(report, "words", SelfTestPage.SecondParagraph, opened.Lines);

        // Screen sharing and remote-desktop tools must see the dimming;
        // Slit, while it reads the screen, must not.
        var capturedCorrectly = false;
        if (opened.Mode == AppMode.Active)
        {
            var spot = DimmedSpot(opened, monitor);
            var seenByOthers = Brightness(spot);
            int seenBySlit;
            using (await overlay.HideFromCaptureAsync())
            {
                seenBySlit = Brightness(spot);
            }
            report["dimmedSpotSeenByOthers"] = seenByOthers;
            report["dimmedSpotSeenBySlit"] = seenBySlit;
            capturedCorrectly = seenByOthers < DimmedBelow && seenBySlit > ClearAbove;
        }

        controller.HandleKeyDown(NativeMethods.VK_DOWN);
        controller.HandleKeyDown(NativeMethods.VK_DOWN);
        await Task.Delay(AnimationSettle);
        var lineAfterArrows = controller.State.ActiveLineIndex;
        report["lineAfterTwoDownArrows"] = lineAfterArrows;
        Save(bounds, Path.Combine(outputDirectory, "3-third-line.png"));

        // One more line either side of the open one, and the tint.
        settings.Update(current => current with { VisibleLines = 2, HighlightColorEnabled = true });
        await Task.Delay(AnimationSettle);
        Save(bounds, Path.Combine(outputDirectory, "4-wider-opening-tinted.png"));
        settings.Update(_ => new AppSettings());

        controller.HandleKeyDown(NativeMethods.VK_ESCAPE);
        controller.HandleControl(isHeld: false, x, y);
        await Task.Delay(PollInterval);
        report["modeAfterEscape"] = controller.State.Mode.ToString();

        return previewShown
            && opened.Mode == AppMode.Active
            && opened.ActiveLineIndex == 0
            && opened.Lines.Count >= MinimumLines
            && readCorrectly
            && capturedCorrectly
            && lineAfterArrows == 2
            && controller.State.Mode == AppMode.Idle;
    }

    /// <summary>
    /// The quick way in: Ctrl and a click with no pause, so nothing has been
    /// outlined and the screen is read with the loading bubble already up,
    /// right on the clicked word.
    /// </summary>
    private static async Task<bool> ClickAtOnceAsync(
        Dictionary<string, object?> report, SessionController controller, SelfTestPage page)
    {
        var (x, y) = page.FirstParagraphTarget();
        controller.HandleControl(isHeld: true, x, y);
        report["quickClickMilliseconds"] = await ClickAndWaitAsync(controller, x, y);

        var opened = controller.State;
        report["quickClickMode"] = opened.Mode.ToString();
        report["quickClickLines"] = opened.Lines.Select(line => line.Text).ToList();
        var readCorrectly = ReadsAs(report, "quickClickWords", SelfTestPage.FirstParagraph, opened.Lines);

        controller.HandleKeyDown(NativeMethods.VK_ESCAPE);
        controller.HandleControl(isHeld: false, x, y);
        await Task.Delay(PollInterval);

        return opened.Mode == AppMode.Active && readCorrectly && controller.State.Mode == AppMode.Idle;
    }

    /// <returns>How long the click took to open a session, or to give up.</returns>
    private static async Task<long> ClickAndWaitAsync(SessionController controller, int x, int y)
    {
        var timer = Stopwatch.StartNew();
        controller.HandleLeftDown(x, y);
        while (controller.State.Mode == AppMode.Detecting && timer.Elapsed < DetectionTimeout)
        {
            await Task.Delay(PollInterval);
        }
        return timer.ElapsedMilliseconds;
    }

    /// <summary>
    /// Whether the lines read are the paragraph on the page: nearly all of its
    /// words, few others, and no row in two pieces. A row in pieces means
    /// something of Slit's own, like the loading bubble, was in the capture.
    /// </summary>
    private static bool ReadsAs(
        Dictionary<string, object?> report, string name, string paragraph, IReadOnlyList<TextLine> lines)
    {
        var expected = Words(paragraph);
        var read = Words(string.Join(' ', lines.Select(line => line.Text)));
        var matching = read.Count(expected.Contains);
        var rowsInPieces = SplitRows(lines);
        report[name] = $"{matching} of {expected.Count} read, {read.Count} found, {rowsInPieces} rows in pieces";

        return matching >= expected.Count * WordsRequired
            && read.Count <= expected.Count * WordsAllowed
            && rowsInPieces == 0;
    }

    private static List<string> Words(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => word.Trim('.', ',').ToLowerInvariant())
            .Where(word => word.Length > 0)
            .ToList();

    /// <summary>How many neighbouring lines sit on the same row of text.</summary>
    private static int SplitRows(IReadOnlyList<TextLine> lines) =>
        lines.Zip(lines.Skip(1)).Count(pair =>
        {
            var overlap = Math.Min(pair.First.Rect.MaxY, pair.Second.Rect.MaxY)
                - Math.Max(pair.First.Rect.Y, pair.Second.Rect.Y);
            return overlap > Math.Min(pair.First.Rect.Height, pair.Second.Rect.Height) * SameRowOverlap;
        });

    /// <summary>
    /// A few pixels in the left margin of the reading panel: dimmed, clear of
    /// the text and of the opening.
    /// </summary>
    private static RectPx DimmedSpot(ReadingState state, MonitorContext monitor)
    {
        var panel = SlitGeometry.PanelRect(state.OverlayRegion);
        var spot = monitor.ToScreen(new RectD(panel.X + SpotInset, panel.MidY, SpotSize, SpotSize));
        return new RectPx(
            (int)Math.Round(spot.X), (int)Math.Round(spot.Y),
            (int)Math.Ceiling(spot.Width), (int)Math.Ceiling(spot.Height));
    }

    /// <summary>How bright the first pixel of a region of the screen is, 0 to 255.</summary>
    private static int Brightness(RectPx region)
    {
        var image = ScreenCapture.Region(region)
            ?? throw new InvalidOperationException("The screen could not be captured.");
        return (image.Bgra[0] + image.Bgra[1] + image.Bgra[2]) / 3;
    }

    /// <summary>Photograph a region of the screen, overlay included, as a PNG.</summary>
    private static void Save(RectPx region, string path)
    {
        var image = ScreenCapture.Region(region)
            ?? throw new InvalidOperationException("The screen could not be captured.");
        var bitmap = BitmapSource.Create(
            image.Width, image.Height, 96, 96, PixelFormats.Bgr32, null, image.Bgra, image.Width * 4);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
