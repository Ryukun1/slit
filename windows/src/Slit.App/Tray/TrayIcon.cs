using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Slit.App.Settings;
using Slit.Core;

namespace Slit.App.Tray;

/// <summary>
/// Slit's icon in the notification area, with a menu for the settings used
/// most and for quitting. Slit has no other window.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private const string IconResource = "slit.ico";
    private const string Tooltip = "Slit: hold Ctrl and click a paragraph";
    private static readonly double[] DimChoices = [0.25, 0.45, 0.65, 0.85];

    private readonly SettingsStore _settings;
    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu;

    public TrayIcon(SettingsStore settings, Action quit)
    {
        _settings = settings;
        _menu = new ContextMenuStrip();
        _menu.Opening += (_, _) => Rebuild(quit);
        Rebuild(quit);

        _icon = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = Tooltip,
            ContextMenuStrip = _menu,
            Visible = true,
        };
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }

    /// <summary>Rebuilt each time it opens, so the ticks always show the current settings.</summary>
    private void Rebuild(Action quit)
    {
        var current = _settings.Current;
        _menu.Items.Clear();

        _menu.Items.Add(new ToolStripMenuItem("Hold Ctrl and click a paragraph") { Enabled = false });
        _menu.Items.Add(new ToolStripMenuItem("↓ ↑ change line  ·  Esc stops") { Enabled = false });
        _menu.Items.Add(new ToolStripSeparator());

        var dim = new ToolStripMenuItem("Dim");
        dim.DropDownItems.AddRange(DimChoices
            .Select(choice => Choice(
                choice.ToString("P0", CultureInfo.CurrentCulture),
                isChosen: Math.Abs(current.DimOpacity - choice) < 0.01,
                settings => settings with { DimOpacity = choice }))
            .ToArray<ToolStripItem>());
        _menu.Items.Add(dim);

        var lines = new ToolStripMenuItem("Visible lines");
        lines.DropDownItems.AddRange(Enumerable
            .Range(AppSettings.MinVisibleLines, AppSettings.MaxVisibleLines - AppSettings.MinVisibleLines + 1)
            .Select(count => Choice(
                count.ToString(CultureInfo.CurrentCulture),
                isChosen: current.VisibleLines == count,
                settings => settings with { VisibleLines = count }))
            .ToArray<ToolStripItem>());
        _menu.Items.Add(lines);

        _menu.Items.Add(Choice(
            "Outline the opening", current.SlitOutlineEnabled,
            settings => settings with { SlitOutlineEnabled = !settings.SlitOutlineEnabled }));
        _menu.Items.Add(Choice(
            "Tint the open line", current.HighlightColorEnabled,
            settings => settings with { HighlightColorEnabled = !settings.HighlightColorEnabled }));
        _menu.Items.Add(Choice(
            "Outline the paragraph while Ctrl is held", current.HoverPreviewEnabled,
            settings => settings with { HoverPreviewEnabled = !settings.HoverPreviewEnabled }));

        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(new ToolStripMenuItem("Quit Slit", image: null, (_, _) => quit()));
    }

    private ToolStripMenuItem Choice(string text, bool isChosen, Func<AppSettings, AppSettings> change) =>
        new(text, image: null, (_, _) => _settings.Update(change)) { Checked = isChosen };

    private static Icon LoadIcon()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(IconResource);
        if (stream is null)
        {
            Log.Error($"The icon resource {IconResource} is missing; using a default icon");
            return SystemIcons.Application;
        }
        return new Icon(stream, SystemInformation.SmallIconSize);
    }
}
