using System.Drawing;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace SnapStack.Windows;

internal sealed class TrayService : IDisposable
{
    private readonly Forms.ContextMenuStrip _menu = new();
    private readonly Forms.NotifyIcon _tray = new();
    private readonly Icon _icon;
    private readonly Forms.ToolStripMenuItem _capture;
    internal Forms.ContextMenuStrip Menu => _menu;

    internal TrayService(Controller app, Dispatcher dispatcher)
    {
        _icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? (Icon)SystemIcons.Application.Clone();
        _menu.ShowImageMargin = false;
        Forms.ToolStripMenuItem Item(string name, Action command)
        {
            var item = new Forms.ToolStripMenuItem(name);
            item.Click += (_, _) => dispatcher.InvokeAsync(command);
            _menu.Items.Add(item);
            return item;
        }
        _capture = Item("Capture region", app.Capture);
        Item("Open editor", app.Editor);
        Item("Show capture dock", app.Dock);
        Item("Import images…", app.Import);
        _menu.Items.Add(new Forms.ToolStripSeparator());
        Item("Settings…", app.Settings);
        Item("Help", app.Help);
        Item("About SnapStack", app.About);
        _menu.Items.Add(new Forms.ToolStripSeparator());
        Item("Exit SnapStack", app.Quit);
        _tray.Icon = _icon;
        _tray.ContextMenuStrip = _menu;
        _tray.DoubleClick += (_, _) => dispatcher.InvokeAsync(app.Activate);
        SetHotkey(app.Preferences.Shortcut);
        _tray.Visible = true;
    }

    internal void SetHotkey(string shortcut)
    {
        _capture.ShortcutKeyDisplayString = shortcut;
        _tray.Text = "SnapStack · " + (shortcut.Length > 0 ? shortcut : "Capture");
    }

    public void Dispose()
    {
        _tray.Visible = false;
        _tray.Dispose();
        _menu.Dispose();
        _icon.Dispose();
    }
}
