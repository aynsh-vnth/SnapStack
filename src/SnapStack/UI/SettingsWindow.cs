using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SnapStack.Windows;
using static SnapStack.UI.Ui;

namespace SnapStack.UI;

internal sealed class SettingsWindow : Window
{
    private readonly TextBox _shortcut = Input("Capture shortcut");
    private readonly ComboBox _theme = Combo("Theme", ["Follow Windows", "Light", "Dark"], 0);
    private readonly ComboBox _format = Combo("Default format", ["PNG", "JPEG"], 0);
    private readonly ComboBox _layout = Combo("Default layout", Layouts[..5], 0);
    private readonly ComboBox _marker = Combo("Gap Cut indicator", Markers, 0);
    private readonly ComboBox _background = Combo("Background", Fills, 0);
    private readonly TextBox _color = Input("Custom colour in hex", max: 7);
    private readonly TextBox _padding = Input("Outer padding", max: 3);
    private readonly TextBox _spacing = Input("Region spacing", max: 3);
    private readonly CheckBox _copy = Toggle("Copy on Finish (otherwise Save As)", true);
    private readonly CheckBox _notify = Toggle("Show brief confirmations", true);
    private readonly CheckBox _tray = Toggle("Keep running in the tray when closed", true);
    private readonly CheckBox _start = Toggle("Start in the tray with Windows", false);
    private readonly TextBlock _error = Text("", 12, "Danger");
    private readonly Controller _app;

    internal SettingsWindow(Controller app)
    {
        _app = app;
        Ui.WindowStyle(this, "SnapStack settings", 560, 679);
        MinWidth = Math.Min(445, Width);
        MinHeight = Math.Min(395, Height);
        ShowInTaskbar = false;
        _shortcut.IsReadOnly = true;
        _shortcut.ToolTip = "Focus this field, then press the new shortcut";
        _shortcut.PreviewKeyDown += (_, e) =>
        {
            if (e.Key is Key.Tab or Key.Escape) return;
            e.Handled = true;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (!Hotkey.IsAllowed(key)) return;
            var value = new Hotkey(Keyboard.Modifiers, key).ToString();
            if (Hotkey.TryParse(value, out var parsed)) { _shortcut.Text = parsed.ToString(); _error.Text = ""; }
            else _error.Text = "Include Ctrl, Alt or Win with the key.";
        };
        _background.SelectionChanged += (_, _) => _color.IsEnabled = _background.SelectedIndex == (int)FillKind.Custom;
        var resetKey = Link("Use default", () => _shortcut.Text = new Preferences().Shortcut);
        var save = Ui.Button("Save settings", SaveChanges, primary: true);
        save.IsDefault = true;
        var cancel = Ui.Button("Cancel", Close);
        cancel.IsCancel = true;
        var actions = Split(Link("Reset defaults", () => LoadValues(new Preferences(), false)),
            Row(cancel, save.Margin(8)));
        _error.TextWrapping = TextWrapping.Wrap;
        LoadValues(app.Preferences, Native.StartsWithWindows());
        var body = Column(
            Text("Settings", 22, "Text", true),
            Body("Layout defaults apply to new sessions. Press a new key combination in the shortcut field to change it.", 12.5).Margin(0, 4, 0, 15),
            Field("Capture shortcut", GridCols("* auto", _shortcut, resetKey.Margin(8))),
            Pair("Theme", _theme, "Save format", _format),
            Pair("Default layout", _layout, "Gap Cut indicator", _marker),
            Pair("Background", _background, "Custom hex colour", _color),
            Pair("Padding · 0–256 px", _padding, "Spacing · 0–128 px", _spacing),
            _copy, _notify, _tray, _start);
        Content = GridRows("* auto auto", Scroll(body), _error.Margin(0, 8), actions.Margin(0, 12)).Margin(22, 19, 22, 18);
    }

    private static Grid Pair(string left, Control first, string right, Control second) =>
        GridCols("* *", Field(left, first).Margin(0, 0, 7, 13), Field(right, second).Margin(7, 0, 0, 13));

    private void LoadValues(Preferences value, bool start)
    {
        _shortcut.Text = value.Shortcut;
        _theme.SelectedIndex = (int)value.Theme;
        _format.SelectedIndex = (int)value.Format;
        _layout.SelectedIndex = (int)value.Style.Layout;
        _marker.SelectedIndex = (int)value.Marker;
        _background.SelectedIndex = (int)value.Style.Background;
        _color.Text = value.Style.ColorHex;
        _color.IsEnabled = value.Style.Background == FillKind.Custom;
        _padding.Text = value.Style.Padding.ToString();
        _spacing.Text = value.Style.Spacing.ToString();
        _copy.IsChecked = value.CopyOnFinish;
        _notify.IsChecked = value.Notify;
        _tray.IsChecked = value.CloseToTray;
        _start.IsChecked = start;
        _error.Text = "";
    }

    private void SaveChanges()
    {
        if (!int.TryParse(_padding.Text, out int padding) || padding < 0 || padding > 256 ||
            !int.TryParse(_spacing.Text, out int spacing) || spacing < 0 || spacing > 128)
        {
            _error.Text = "Enter whole numbers in the displayed padding and spacing ranges.";
            return;
        }
        if (_color.IsEnabled && !StyleOptions.IsHex(_color.Text))
        {
            _error.Text = "Enter a colour in #RRGGBB format.";
            return;
        }
        var next = new Preferences
        {
            Shortcut = _shortcut.Text, Format = (ExportKind)_format.SelectedIndex, Theme = (ThemeKind)_theme.SelectedIndex,
            Marker = (MarkerKind)_marker.SelectedIndex, CopyOnFinish = _copy.IsChecked == true,
            Notify = _notify.IsChecked == true, CloseToTray = _tray.IsChecked == true,
            Welcomed = _app.Preferences.Welcomed,
            Style = new StyleOptions
            {
                Layout = (LayoutKind)_layout.SelectedIndex, Background = (FillKind)_background.SelectedIndex,
                ColorHex = _color.Text, Padding = padding, Spacing = spacing
            }
        };
        try
        {
            _app.SaveSettings(next.Validated(), _start.IsChecked == true);
            DialogResult = true;
        }
        catch (Exception e) { _error.Text = e.Message; }
    }
}
