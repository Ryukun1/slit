using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Slit.App.Platform;
using Slit.Core;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace Slit.App.Detection;

/// <summary>
/// One detection pass: the paragraphs found, nearest the pointer first, in
/// the overlay coordinates of <paramref name="Monitor"/>.
/// </summary>
/// <param name="Window">Frame of the window under the pointer, or null over the desktop.</param>
internal sealed record DetectionResult(IReadOnlyList<TextBlock> Blocks, RectPx? Window, MonitorContext Monitor);

/// <summary>
/// Reads the text near a point on screen: captures the window under the
/// pointer, runs Windows' built-in text recognition on it, and groups the
/// lines into paragraphs. Everything happens on this PC.
/// </summary>
internal sealed class TextDetector
{
    /// <summary>
    /// Height of the strip at the top of a window treated as toolbar chrome
    /// (title bar, toolbar and a browser's tab bar).
    /// </summary>
    private const double ToolbarHeight = 90;

    /// <summary>A window smaller than this either way is not worth reading alone.</summary>
    private const double MinRegionSide = 50;

    private readonly OcrEngine _engine;

    /// <summary>
    /// Each read holds a full picture of the window, and holding Ctrl while
    /// moving between windows asks for several in a row. Two lets a click be
    /// read while a preview's read is still finishing; more would only pile
    /// pictures up in memory.
    /// </summary>
    private const int MaxReadsAtOnce = 2;

    private readonly SemaphoreSlim _reads = new(MaxReadsAtOnce, MaxReadsAtOnce);

    private TextDetector(OcrEngine engine)
    {
        _engine = engine;
    }

    /// <summary>The recogniser's language, e.g. "en-GB".</summary>
    public string Language => _engine.RecognizerLanguage.LanguageTag;

    /// <summary>
    /// A detector using the user's Windows languages, or null when no
    /// text-recognition language is installed.
    /// </summary>
    public static TextDetector? Create() =>
        OcrEngine.TryCreateFromUserProfileLanguages() is { } engine ? new TextDetector(engine) : null;

    /// <summary>Find the paragraphs around a screen pixel.</summary>
    /// <param name="sensitivity">See <see cref="AppSettings.ParagraphBreakSensitivity"/>.</param>
    public async Task<DetectionResult> DetectAsync(int x, int y, double sensitivity)
    {
        var monitor = MonitorContext.FromPoint(x, y);
        var pointer = monitor.ToLocal(x, y);
        var window = WindowFinder.FrameAt(x, y);

        // A click inside the toolbar strip means the user wants that text, so
        // the strip is only filtered when the click is elsewhere.
        RectD? band = window is { } frame ? ToolbarBand(monitor.ToLocal(frame)) : null;
        if (band is { } strip && strip.Contains(pointer)) band = null;
        var options = new LayoutAnalyzer.Options(sensitivity, band);

        if (window is { } target && target.Intersect(monitor.Bounds) is { } region && IsWorthReading(region, monitor))
        {
            var inWindow = Paragraphs(await RecognizeAsync(region, monitor), options, pointer);
            if (inWindow.Count > 0) return new DetectionResult(inWindow, window, monitor);
        }

        // Fallback: the whole monitor the pointer is on.
        var onScreen = Paragraphs(await RecognizeAsync(monitor.Bounds, monitor), options, pointer);
        return new DetectionResult(onScreen, window, monitor);
    }

    private static IReadOnlyList<TextBlock> Paragraphs(
        IReadOnlyList<TextLine> lines, LayoutAnalyzer.Options options, PointD pointer) =>
        BlockFinder.SortedByDistance(LayoutAnalyzer.Paragraphs(lines, options), pointer);

    private static RectD ToolbarBand(RectD window) =>
        new(window.X, window.Y, window.Width, Math.Min(ToolbarHeight, window.Height));

    private static bool IsWorthReading(RectPx region, MonitorContext monitor) =>
        region.Width > MinRegionSide * monitor.Scale && region.Height > MinRegionSide * monitor.Scale;

    /// <summary>
    /// Capture a region and recognise its text, off the calling thread. Lines
    /// come back in the monitor's overlay coordinates.
    /// </summary>
    private Task<IReadOnlyList<TextLine>> RecognizeAsync(RectPx region, MonitorContext monitor) =>
        Task.Run<IReadOnlyList<TextLine>>(async () =>
        {
            await _reads.WaitAsync();
            try
            {
                return await RecognizeNowAsync(region, monitor);
            }
            finally
            {
                _reads.Release();
            }
        });

    private async Task<IReadOnlyList<TextLine>> RecognizeNowAsync(RectPx region, MonitorContext monitor)
    {
        var scale = CaptureScaling.For(
            region.Width, region.Height, monitor.Scale,
            (int)Math.Min(OcrEngine.MaxImageDimension, int.MaxValue));
        var image = ScreenCapture.Region(region, scale);
        if (image is null) return Array.Empty<TextLine>();

        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(
            image.Bgra.AsBuffer(), BitmapPixelFormat.Bgra8, image.Width, image.Height,
            BitmapAlphaMode.Ignore);
        var result = await _engine.RecognizeAsync(bitmap);

        // Image pixels back to screen pixels, then to overlay coordinates.
        var scaleX = (double)image.Width / region.Width;
        var scaleY = (double)image.Height / region.Height;
        RectD ToOverlay(Windows.Foundation.Rect box) => new(
            (box.X / scaleX + region.Left - monitor.Bounds.Left) / monitor.Scale,
            (box.Y / scaleY + region.Top - monitor.Bounds.Top) / monitor.Scale,
            box.Width / scaleX / monitor.Scale,
            box.Height / scaleY / monitor.Scale);

        return result.Lines
            .SelectMany(line => OcrLineBuilder.Lines(
                line.Words.Select(word => new Core.OcrWord(word.Text, ToOverlay(word.BoundingRect))).ToList()))
            .ToList();
    }
}
