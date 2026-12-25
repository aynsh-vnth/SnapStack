using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using SnapStack.Windows;
using static SnapStack.UI.Ui;

namespace SnapStack.UI;

internal sealed class DockWindow : Window
{
    private readonly Controller _app;
    private readonly TextBlock _count = Text("", 13, "Text", true);
    private readonly TextBlock _feedback = Text("", 11.5, "Success", true);
    private readonly RegionList _regions;
    private readonly ComboBox _layout;
    private readonly Button _undo, _previous, _next, _remove, _finish, _add;
    private bool _sync;

    internal DockWindow(Controller app)
    {
        _app = app;
        Ui.WindowStyle(this, "SnapStack — Capture dock", 474, 177);
        WindowStyle = System.Windows.WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        _regions = new RegionList(app, true);
        _add = Ui.Button("Add", app.Capture, Plus);
        _undo = IconButton(Ui.Undo, "Undo · Ctrl+Z", app.Undo);
        _previous = IconButton(Back, "Move earlier · Ctrl+Up", () => app.MoveSelected(-1));
        _next = IconButton(Forward, "Move later · Ctrl+Down", () => app.MoveSelected(1));
        _remove = IconButton(Trash, "Remove region · Delete", app.Remove);
        var cancel = IconButton(Ui.Close, "Discard session", app.Discard);
        var hide = IconButton("\uE921", "Hide to tray · Esc", Hide);
        var grip = Row(Glyph("\uE76F", 14).Margin(0, 0, 7), _count, _feedback.Margin(10));
        grip.Cursor = Cursors.SizeAll;
        grip.Background = Brushes.Transparent;
        grip.MouseLeftButtonDown += (_, e) =>
        {
            if (e.LeftButton == MouseButtonState.Pressed) DragMove();
        };
        var header = Split(grip, Row(_undo, _previous, _next, _remove, hide, cancel));
        _layout = Combo("Layout", Layouts, 0);
        _layout.SelectionChanged += (_, _) =>
        {
            if (!_sync && _layout.SelectedIndex >= 0)
                _app.ChangeStyle(app.Style with { Layout = (LayoutKind)_layout.SelectedIndex });
        };
        _finish = Ui.Button("", app.Finish, primary: true);
        var edit = Ui.Button("Edit", app.Editor, Ui.Edit);
        var actions = GridCols("81 133 80 *", _add.Margin(0, 0, 7), _layout.Margin(0, 0, 7), edit.Margin(0, 0, 7), _finish);
        var panel = GridRows("34 * 37", header, _regions.Margin(0, 3, 0, 4), actions);
        var frame = Box(panel, "Surface", 11, outline: true);
        frame.Padding = new Thickness(12, 6, 12, 12);
        Content = frame;
        Loaded += (_, _) => Position();
        PreviewKeyDown += (_, e) => _app.Keys(e, false);
        Closing += OnClosing;
    }

    internal void Position()
    {
        var work = System.Windows.Forms.Screen.FromPoint(Native.Pointer).WorkingArea;
        nint hwnd = new WindowInteropHelper(this).Handle;
        var dpi = VisualTreeHelper.GetDpi(this);
        int left = Math.Max(work.Left, work.Right - (int)(Width * dpi.DpiScaleX) - 16);
        int top = Math.Max(work.Top, work.Bottom - (int)(Height * dpi.DpiScaleY) - 16);
        Native.SetWindowPos(hwnd, -1, left, top, 0, 0, 0x0011);
    }

    internal void RefreshView(bool rebuild = true)
    {
        _sync = true;
        var s = _app.Session;
        _count.Text = $"{s.Count} region" + (s.Count == 1 ? "" : "s");
        _feedback.Text = _app.Status.StartsWith("Added ", StringComparison.Ordinal)
            ? "✓ " + _app.Status[6..] : _app.Status == "Region removed · Ctrl+Z to undo" ? "Removed" : "";
        _regions.Sync(rebuild);
        _undo.IsEnabled = s.UndoLabel != null;
        _previous.IsEnabled = s.SelectedIndex > 0;
        _next.IsEnabled = s.SelectedIndex >= 0 && s.SelectedIndex < s.Count - 1;
        _remove.IsEnabled = _finish.IsEnabled = s.Count > 0;
        _finish.Content = _app.FinishText;
        _finish.ToolTip = _app.FinishText + " · Enter";
        Ui.Name(_finish, _app.FinishText);
        _add.ToolTip = "Capture another region · " + _app.Shortcut;
        _layout.ItemsSource = s.Count == 2 ? Layouts : Layouts[..5];
        _layout.SelectedIndex = (int)_app.Style.Layout;
        _sync = false;
    }

    internal void ClearSession() => _regions.ResetList();

    internal void FocusSelected()
    {
        if (_regions.SelectedItem is ListBoxItem current) current.Focus();
        else _regions.Focus();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_app.Exiting) return;
        e.Cancel = true;
        _app.CloseView(this);
    }
}

internal sealed class Notice : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    internal Notice(string message)
    {
        WindowStyle = System.Windows.WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        FontFamily = Ui.Font;
        SizeToContent = SizeToContent.WidthAndHeight;
        Content = Box(Row(new Image { Source = Logo, Width = 24, Height = 24 }.Margin(0, 0, 10),
            Text(message, 13, "Text", true)), "Surface", 14, outline: true);
        Loaded += (_, _) =>
        {
            Left = Math.Max(0, SystemParameters.WorkArea.Right - ActualWidth - 16);
            Top = Math.Max(0, SystemParameters.WorkArea.Bottom - ActualHeight - 16);
            _timer.Start();
        };
        _timer.Tick += (_, _) => Close();
        Closed += (_, _) => _timer.Stop();
    }
}
