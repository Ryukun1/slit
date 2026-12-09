using System.Text.Json;

namespace Slit.Core;

/// <summary>What the user can change. Immutable: a change makes a new copy.</summary>
public sealed record AppSettings
{
    public const double MinDimOpacity = 0.1;
    public const double MaxDimOpacity = 1.0;
    public const int MinVisibleLines = 1;
    public const int MaxVisibleLines = 5;
    public const double MinBreakSensitivity = 1.0;
    public const double MaxBreakSensitivity = 5.0;
    private const double DefaultTintRed = 1.0;
    private const double DefaultTintGreen = 0.93;
    private const double DefaultTintBlue = 0.55;

    /// <summary>How dark the covered text is, 0 to 1.</summary>
    public double DimOpacity { get; init; } = 0.45;

    /// <summary>How many lines the opening shows at once.</summary>
    public int VisibleLines { get; init; } = 1;

    /// <summary>Thin lines around the slit's opening.</summary>
    public bool SlitOutlineEnabled { get; init; } = true;

    /// <summary>A light tint over the open line. The default colour is a soft yellow.</summary>
    public bool HighlightColorEnabled { get; init; }
    public double HighlightColorR { get; init; } = DefaultTintRed;
    public double HighlightColorG { get; init; } = DefaultTintGreen;
    public double HighlightColorB { get; init; } = DefaultTintBlue;

    /// <summary>While the modifier is held, outline the paragraph a click would select.</summary>
    public bool HoverPreviewEnabled { get; init; } = true;

    /// <summary>
    /// How much bigger than the normal line gap a gap must be before it counts
    /// as a paragraph break.
    /// </summary>
    public double ParagraphBreakSensitivity { get; init; } = 1.8;

    /// <summary>The same settings with every value brought into its allowed range.</summary>
    public AppSettings Normalized() => this with
    {
        DimOpacity = Clamp(DimOpacity, MinDimOpacity, MaxDimOpacity, fallback: 0.45),
        VisibleLines = Math.Clamp(VisibleLines, MinVisibleLines, MaxVisibleLines),
        HighlightColorR = Clamp(HighlightColorR, 0, 1, fallback: DefaultTintRed),
        HighlightColorG = Clamp(HighlightColorG, 0, 1, fallback: DefaultTintGreen),
        HighlightColorB = Clamp(HighlightColorB, 0, 1, fallback: DefaultTintBlue),
        ParagraphBreakSensitivity = Clamp(
            ParagraphBreakSensitivity, MinBreakSensitivity, MaxBreakSensitivity, fallback: 1.8),
    };

    private static double Clamp(double value, double min, double max, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}

/// <summary>Reads and writes settings as JSON, never trusting what it reads.</summary>
public static class SettingsJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static string Serialize(AppSettings settings) =>
        JsonSerializer.Serialize(settings.Normalized(), Options);

    /// <summary>
    /// The settings in <paramref name="json"/>, with out-of-range values
    /// corrected. Text that is not valid settings JSON throws
    /// <see cref="JsonException"/>, so the caller can say the file was bad.
    /// </summary>
    public static AppSettings Deserialize(string json)
    {
        var settings = JsonSerializer.Deserialize<AppSettings>(json, Options)
            ?? throw new JsonException("The settings file is empty.");
        return settings.Normalized();
    }
}
