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
/// that the overlay lands on the text, and that Slit does not read its own
/// overlay back as part of the page. It photographs only its own page, and
/// installs no keyboard or mouse hooks.
/// </summary>
internal static class SelfTestRunner
{
    private const string ReportFile = "report.json";
    private const int MinimumLines = 3;
    private static readonly TimeSpan PageSettle = TimeSpan.FromMilliseconds(900);
    private static readonly TimeSpan PreviewWait = TimeSpan.FromMilliseconds(2000);
    private static readonly TimeSpan DetectionTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan AnimationSettle = TimeSpan.FromMilliseconds(1200);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);
    /// <summary>Time for the screen to redraw after the overlay is let into captures.</summary>
    private static readonly TimeSpan CaptureSettle = TimeSpan.FromMilliseconds(120);
    /// <summary>Two lines overlapping by more than this share of their height are on one row.</summary>
    private const double SameRowOverlap = 0.5;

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

            var (x, y) = page.ClickTarget();
            var bounds = page.BoundsOnScreen();
            var monitor = MonitorContext.FromPoint(x, y);
            report["language"] = detector.Language;
            report["monitorScale"] = monitor.Scale;
            report["monitorPixels"] = $"{monitor.Bounds.Width}x{monitor.Bounds.Height}";
            report["pagePixels"] = $"{bounds.Width}x{bounds.Height}";

            // Ctrl held over the paragraph: its outline should appear.
            controller.HandleControl(isHeld: true, x, y);
            await Task.Delay(PreviewWait);
            report["previewShown"] = controller.State.PreviewRect is not null;
            await SaveAsync(overlay, bounds, Path.Combine(outputDirectory, "1-preview.png"));

            // The click: text is read and the panel opens on the first line.
            var timer = Stopwatch.StartNew();
            controller.HandleLeftDown(x, y);
            while (controller.State.Mode == AppMode.Detecting && timer.Elapsed < DetectionTimeout)
            {
                await Task.Delay(PollInterval);
            }
            report["detectionMilliseconds"] = timer.ElapsedMilliseconds;
            await Task.Delay(AnimationSettle);
            await SaveAsync(overlay, bounds, Path.Combine(outputDirectory, "2-first-line.png"));

            var opened = controller.State;
            report["modeAfterClick"] = opened.Mode.ToString();
            report["lineOnOpen"] = opened.ActiveLineIndex;
            report["lines"] = opened.Lines.Select(line => line.Text).ToList();
            report["lineRects"] = opened.Lines
                .Select(line => string.Create(
                    CultureInfo.InvariantCulture,
                    $"{line.Rect.X:F1},{line.Rect.Y:F1} {line.Rect.Width:F1}x{line.Rect.Height:F1}"))
                .ToList();

            // A row read as two pieces means something of Slit's own was in
            // the capture: the loading bubble sits right on the clicked word.
            var splitRows = SplitRows(opened.Lines);
            report["rowsReadInPieces"] = splitRows;

            controller.HandleKeyDown(NativeMethods.VK_DOWN);
            controller.HandleKeyDown(NativeMethods.VK_DOWN);
            await Task.Delay(AnimationSettle);
            report["lineAfterTwoDownArrows"] = controller.State.ActiveLineIndex;
            await SaveAsync(overlay, bounds, Path.Combine(outputDirectory, "3-third-line.png"));

            // One more line either side of the open one, and the tint.
            settings.Update(current => current with { VisibleLines = 2, HighlightColorEnabled = true });
            await Task.Delay(AnimationSettle);
            await SaveAsync(overlay, bounds, Path.Combine(outputDirectory, "4-wider-opening-tinted.png"));

            controller.HandleKeyDown(NativeMethods.VK_ESCAPE);
            await Task.Delay(PollInterval);
            report["modeAfterEscape"] = controller.State.Mode.ToString();

            var expected = Words(SelfTestPage.SecondParagraph);
            var read = Words(string.Join(' ', opened.Lines.Select(line => line.Text)));
            var matching = read.Count(expected.Contains);
            report["wordsExpected"] = expected.Count;
            report["wordsRead"] = read.Count;
            report["wordsMatching"] = matching;

            passed = opened.Mode == AppMode.Active
                && opened.ActiveLineIndex == 0
                && opened.Lines.Count >= MinimumLines
                && splitRows == 0
                && matching >= expected.Count * 0.9
                && read.Count <= expected.Count * 1.1
                && controller.State.Mode == AppMode.Idle;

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
    /// Photograph a region of the screen as a PNG, overlay included. The
    /// overlay is normally left out of captures, so it is let in for the
    /// length of the photograph and no longer.
    /// </summary>
    private static async Task SaveAsync(OverlayWindow overlay, RectPx region, string path)
    {
        overlay.SetExcludedFromCapture(false);
        try
        {
            await Task.Delay(CaptureSettle);
            Save(region, path);
        }
        finally
        {
            overlay.SetExcludedFromCapture(true);
        }
        await Task.Delay(CaptureSettle);
    }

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
