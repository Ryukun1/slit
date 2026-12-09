namespace Slit.Core;

/// <summary>How much to enlarge a screen capture before its text is recognised.</summary>
public static class CaptureScaling
{
    /// <summary>
    /// Text is recognised best at about twice its size on a standard-density
    /// screen, so low-density captures are enlarged up to that.
    /// </summary>
    public const double TargetScale = 2.0;

    /// <summary>
    /// The most pixels one capture may hold, about 48 MB of picture. Without a
    /// limit, doubling a maximised window on a large standard-density monitor
    /// costs several hundred megabytes for every read.
    /// </summary>
    public const double MaxPixels = 12_000_000;

    /// <summary>
    /// The scale for a region of real screen pixels: enough to reach
    /// <see cref="TargetScale"/> times standard density, held back so the
    /// picture fits the pixel budget and what the recogniser accepts.
    /// </summary>
    /// <param name="monitorScale">The monitor's density: 1 is standard, 2 is twice that.</param>
    /// <param name="maxImageDimension">The longest side the recogniser takes.</param>
    /// <returns>The scale, or 0 for an empty region.</returns>
    public static double For(int width, int height, double monitorScale, int maxImageDimension)
    {
        if (width <= 0 || height <= 0) return 0;

        var density = double.IsFinite(monitorScale) && monitorScale > 0 ? monitorScale : 1.0;
        var wanted = Math.Clamp(TargetScale / density, 1.0, TargetScale);
        var dimensionLimit = (double)maxImageDimension / Math.Max(width, height);
        var pixelLimit = Math.Sqrt(MaxPixels / ((double)width * height));
        return Math.Max(0, Math.Min(wanted, Math.Min(dimensionLimit, pixelLimit)));
    }
}
