using System;
using System.IO;
using System.Text.Json;
using Slit.Core;

namespace Slit.App.Settings;

/// <summary>
/// The user's settings, kept in %APPDATA%\Slit\settings.json. A file that
/// cannot be read is not used: the defaults apply, and the file is replaced
/// the next time a setting changes.
/// </summary>
internal sealed class SettingsStore
{
    private readonly string? _path;

    private SettingsStore(string? path, AppSettings current)
    {
        _path = path;
        Current = current;
    }

    public AppSettings Current { get; private set; }

    /// <summary>Raised on the thread that made the change, after it is saved.</summary>
    public event Action<AppSettings>? Changed;

    public static SettingsStore Load()
    {
        var path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Slit", "settings.json");
        return new SettingsStore(path, Read(path));
    }

    /// <summary>Settings that are never written to disk, for the self-test.</summary>
    public static SettingsStore InMemory(AppSettings settings) => new(path: null, settings.Normalized());

    public void Update(Func<AppSettings, AppSettings> change)
    {
        var next = change(Current).Normalized();
        if (next == Current) return;

        Current = next;
        Save(next);
        Changed?.Invoke(next);
    }

    private static AppSettings Read(string path)
    {
        try
        {
            return File.Exists(path) ? SettingsJson.Deserialize(File.ReadAllText(path)) : new AppSettings();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            Log.Error($"Could not read {path}; using the default settings", ex);
            return new AppSettings();
        }
    }

    private void Save(AppSettings settings)
    {
        if (_path is not { } path) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // Written beside the real file and swapped in, so a crash or a
            // power cut part-way through cannot leave half a file behind.
            var draft = path + ".new";
            File.WriteAllText(draft, SettingsJson.Serialize(settings));
            File.Move(draft, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The change still applies for this run; it just will not persist.
            Log.Error($"Could not save settings to {path}", ex);
        }
    }
}
