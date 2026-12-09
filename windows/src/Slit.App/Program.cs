using System;
using System.Threading;
using System.Windows;
using Slit.App.Detection;
using Slit.App.Overlay;
using Slit.App.Platform;
using Slit.App.SelfTest;
using Slit.App.Session;
using Slit.App.Settings;
using Slit.App.Tray;

namespace Slit.App;

internal static class Program
{
    private const string SingleInstanceName = @"Local\Slit.SingleInstance";
    private const string SelfTestArgument = "--selftest";

    [STAThread]
    private static int Main(string[] args)
    {
        Log.Init();
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.Error("Slit stopped on an unhandled error", e.ExceptionObject as Exception);

        try
        {
            return args is [SelfTestArgument, var outputDirectory]
                ? SelfTestRunner.Run(outputDirectory)
                : RunApp();
        }
        catch (Exception ex)
        {
            Log.Error("Slit could not start", ex);
            ShowError($"Slit could not start.\n\n{ex.Message}");
            return 1;
        }
    }

    private static int RunApp()
    {
        // A second copy would install a second set of hooks and draw a second
        // overlay; the one already running is the one the user wants.
        using var instance = new Mutex(initiallyOwned: true, SingleInstanceName, out var isFirstInstance);
        if (!isFirstInstance) return 0;

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) =>
        {
            Log.Error("Unhandled error on the UI thread", e.Exception);
            e.Handled = true;
        };

        var detector = TextDetector.Create();
        if (detector is null)
        {
            ShowError(
                "Slit reads text with Windows' built-in text recognition, and no language for it is installed.\n\n"
                + "Open Settings → Time & language → Language & region, add a language with "
                + "\"Optical character recognition\", then start Slit again.");
            return 1;
        }

        var settings = SettingsStore.Load();
        var overlay = new OverlayWindow();
        var controller = new SessionController(overlay, detector, settings);

        // Slit draws everything on the overlay. If something else closes it,
        // quit: left running, Slit would react to Ctrl+click with nothing to
        // show for it.
        var isQuitting = false;
        overlay.Closed += (_, _) =>
        {
            if (isQuitting) return;
            Log.Error("The overlay window was closed from outside; Slit is quitting");
            app.Shutdown();
        };

        using var hooks = new InputHooks(controller);
        if (!hooks.Start())
        {
            ShowError("Slit could not start listening for Ctrl+click. See %LOCALAPPDATA%\\Slit\\slit.log.");
            return 1;
        }

        using var tray = new TrayIcon(settings, () =>
        {
            isQuitting = true;
            app.Shutdown();
        });
        Log.Info($"Slit is running; reading text in {detector.Language}");
        return app.Run();
    }

    private static void ShowError(string message) =>
        MessageBox.Show(message, "Slit", MessageBoxButton.OK, MessageBoxImage.Warning);
}
