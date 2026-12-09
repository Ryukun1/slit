using System;
using System.Globalization;
using System.IO;

namespace Slit.App;

/// <summary>
/// A small log file in %LOCALAPPDATA%\Slit, for the errors a tray app has no
/// window to show.
/// </summary>
internal static class Log
{
    private const long MaxBytes = 1024 * 1024;
    private static readonly object Gate = new();
    private static string? _path;

    public static void Init()
    {
        try
        {
            var directory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Slit");
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "slit.log");
            if (File.Exists(path) && new FileInfo(path).Length > MaxBytes) File.Delete(path);
            _path = path;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Without a log file Slit still works; there is nowhere to report this.
            _path = null;
        }
    }

    public static void Info(string message) => Write("INFO", message);

    public static void Error(string message, Exception? exception = null) =>
        Write("ERROR", exception is null ? message : $"{message}: {exception}");

    private static void Write(string level, string message)
    {
        if (_path is not { } path) return;
        var line = string.Create(
            CultureInfo.InvariantCulture, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {message}{Environment.NewLine}");
        lock (Gate)
        {
            try
            {
                File.AppendAllText(path, line);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Logging must never take the app down.
            }
        }
    }
}
