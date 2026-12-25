using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using static SnapStack.UI.Ui;

namespace SnapStack.UI;

internal sealed class EditorWindow : Window
{
    private readonly Controller _app;
    private readonly RegionList _regions;
    private readonly LayoutPanel _layout;
    private readonly EditPanel _edit;
    private readonly Grid _root;
    private readonly Image _preview = new() { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
    private readonly TextBlock _status = Text("", 12, "Muted");
    private readonly TextBlock _dimensions = Text("", 12, "Muted", true);
    private readonly TextBlock _count = Text("", 14, "Text", true);
    private readonly TextBlock _message = Body("", 13);
    private readonly TextBlock _key = Text("", 12, "AccentText", true);
    private readonly Button _undo, _up, _down, _remove, _save, _copy, _reveal, _gap, _redact, _finish, _dock, _clear, _try;
    private readonly FrameworkElement _empty, _normalPane, _tools, _canvas, _zoom;
    private readonly ScrollViewer _previewScroll;
    private bool _editing, _fullSize, _queued;
    internal bool HasDraft => _editing && _edit.HasDraft;

    internal EditorWindow(Controller app)
    {
        _app = app;
        Ui.WindowStyle(this, "SnapStack", 1148, 708);
        MinWidth = Math.Min(846, Width);
        MinHeight = Math.Min(490, Height);
        _regions = new RegionList(app, false);
        _layout = new LayoutPanel(app);
        _edit = new EditPanel(app, EndEditing, RefreshButtons);
        _undo = IconButton(Ui.Undo, "Undo · Ctrl+Z", app.Undo);
        _up = IconButton(Up, "Move earlier · Ctrl+Up", () => app.MoveSelected(-1));
        _down = IconButton(Down, "Move later · Ctrl+Down", () => app.MoveSelected(1));
        _remove = IconButton(Trash, "Remove · Delete", app.Remove);
        _save = Ui.Button("Save as", app.Save, Save, tip: "Save as PNG or JPEG · Ctrl+S");
        _copy = Ui.Button("Copy image", app.Copy, Copy, true, "Copy and keep editing · Ctrl+C");
        _reveal = Link("Show file", app.Reveal, Folder);
        _gap = Ui.Button("Gap Cut", () => StartEdit(Tool.GapHorizontal), Cut);
        _redact = Ui.Button("Redact", () => StartEdit(Tool.Redact), Shield, tip: "Cover private details with a solid colour");
        _dock = Link("Dock", app.Dock, Stack);
        _clear = Link("Discard", app.Discard);
        _clear.SetResourceReference(Control.ForegroundProperty, "Danger");
        _finish = Ui.Button("Finish", app.Finish, Check);
        _try = Link("Try a local demo", app.Demo);
        var add = Ui.Button("Capture", app.Capture, Camera, true);
        var import = Ui.Button("Import", app.Import, Folder, tip: "Import images · Ctrl+O");
        var paste = IconButton(Ui.Paste, "Paste image · Ctrl+V", app.Paste);
        var options = Row(IconButton(Ui.Help, "Help · F1", app.Help), IconButton(Settings, "Settings", app.Settings),
            IconButton(Exit, "Exit SnapStack", app.Quit));
        var header = Split(Row(Brand(29), add.Margin(23), import.Margin(8), paste.Margin(4)),
            Row(_save, _copy.Margin(8), options.Margin(13)));
        header.VerticalAlignment = VerticalAlignment.Center;
        var left = GridRows("auto * auto auto",
            Split(_count, _undo).Margin(3, 0, 0, 8), _regions,
            Row(_up, _down, _remove).Margin(0, 8, 0, 7),
            Split(_dock, _clear));
        var leftPanel = Box(left, "Surface", 12);
        _normalPane = Scroll(_layout.Margin(16, 10, 16, 18));
        var right = new Grid();
        right.Children.Add(_normalPane);
        right.Children.Add(_edit.Controls);
        var sidePanel = Box(right);
        var zoom = Combo("Preview zoom", ["Fit", "100%"], 0);
        zoom.Width = 82;
        zoom.SelectionChanged += (_, _) => { _fullSize = zoom.SelectedIndex == 1; SchedulePreview(); };
        _zoom = zoom;
        var annotate = Ui.Button("", () => StartEdit(Tool.Outline), Ui.Edit, tip: "Annotate · Outline, arrow or text label");
        _tools = Row(_gap, _redact.Margin(7), annotate.Margin(7));
        var previewHeader = Split(_tools, _zoom);
        var body = Column(Text("Your first region", 21, "Text", true),
            Body("Capture a selection or drop PNG, JPEG or BMP files here.", 14).Margin(0, 8),
            Row(Ui.Button("Capture area", app.Capture, Camera, true), _try.Margin(8)).Margin(0, 18));
        body.MaxWidth = 340;
        _empty = Box(body, "Surface", 24, 13, true);
        _empty.HorizontalAlignment = HorizontalAlignment.Center;
        _empty.VerticalAlignment = VerticalAlignment.Center;
        _message.HorizontalAlignment = HorizontalAlignment.Center;
        _message.MaxWidth = 336;
        _message.Margin = new Thickness(16);
        _message.TextAlignment = TextAlignment.Center;
        RenderOptions.SetBitmapScalingMode(_preview, BitmapScalingMode.HighQuality);
        Ui.Name(_preview, "Combined image preview");
        _previewScroll = new ScrollViewer
        {
            Content = _preview, HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center, Focusable = false
        };
        var stack = new Grid();
        stack.Children.Add(_previewScroll);
        stack.Children.Add(_empty);
        stack.Children.Add(_message);
        _canvas = GridRows("auto * auto", previewHeader, stack.Margin(0, 13, 0, 12),
            Split(_dimensions, _finish)).Margin(17, 13, 17, 13);
        var center = new Grid();
        center.Children.Add(_canvas);
        center.Children.Add(_edit.Canvas);
        var middle = GridCols("198 * 244", leftPanel, Box(center, "Canvas"), sidePanel);
        _status.TextTrimming = TextTrimming.CharacterEllipsis;
        var footer = Split(_status, Row(_reveal, _key.Margin(12)));
        _root = GridRows("62 * 40", Box(header.Margin(17, 0, 14), "Surface"), middle,
            Box(footer.Margin(18, 0, 18), "Surface"));
        Content = _root;
        AllowDrop = true;
        DragOver += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; }
        };
        Drop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files) { app.ImportPaths(files); e.Handled = true; }
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && _editing && Keyboard.FocusedElement is not ComboBox { IsDropDownOpen: true })
            {
                if (HasDraft) CancelDraft(); else EndEditing();
                e.Handled = true;
                return;
            }
            if (_editing && e.Key == Key.Enter && Keyboard.FocusedElement is not TextBox and not ComboBox and not System.Windows.Controls.Button)
            {
                _edit.ApplyPending();
                e.Handled = true;
                return;
            }
            app.Keys(e, true);
        };
        Closing += (_, e) =>
        {
            if (app.Exiting) return;
            e.Cancel = true;
            app.CloseView(this);
        };
        IsVisibleChanged += (_, _) => { if (IsVisible) RefreshView(); else ReleasePreview(); };
        SizeChanged += (_, _) =>
        {
            if (_root.ActualWidth <= 0) return;
            double fit = Math.Min(1, Math.Min(ActualWidth / 886, ActualHeight / 490));
            _root.LayoutTransform = fit < 1 ? new ScaleTransform(fit, fit) : Transform.Identity;
        };
    }

    internal void RefreshView(bool list = true)
    {
        if (_app.Session.Count == 0 && _editing)
        {
            _editing = false;
            _edit.Release();
        }
        _regions.Sync(list);
        _canvas.Show(!_editing);
        _normalPane.Show(!_editing);
        _edit.Canvas.Show(_editing);
        _edit.Controls.Show(_editing);
        if (_editing)
        {
            _preview.Source = null;
            _edit.Sync();
        }
        else
        {
            _layout.Sync();
            SchedulePreview();
        }
        RefreshButtons();
    }

    private void RefreshButtons()
    {
        var s = _app.Session;
        bool any = s.Count > 0;
        _count.Text = $"Regions  ·  {s.Count}";
        _empty.Show(!any);
        _previewScroll.Show(any);
        _regions.IsEnabled = !HasDraft;
        _up.IsEnabled = !HasDraft && s.SelectedIndex > 0;
        _down.IsEnabled = !HasDraft && any && s.SelectedIndex < s.Count - 1;
        _undo.IsEnabled = HasDraft || s.UndoLabel != null;
        _undo.ToolTip = s.UndoLabel is { } label ? $"Undo {label} · Ctrl+Z" : "Undo · Ctrl+Z";
        _remove.IsEnabled = any && !HasDraft;
        _clear.IsEnabled = any || s.UndoLabel != null;
        _tools.IsEnabled = _zoom.IsEnabled = any;
        _copy.IsEnabled = _save.IsEnabled = _finish.IsEnabled = any && !HasDraft;
        _dock.IsEnabled = !HasDraft;
        _finish.ToolTip = _app.FinishText + " and clear this session · Enter";
        _reveal.Show(_app.LastExport != null);
        _key.Text = _app.Shortcut;
        _status.Text = _app.Status;
        _status.ToolTip = _app.Status;
    }

    private void SchedulePreview()
    {
        if (_queued) return;
        _queued = true;
        Dispatcher.InvokeAsync(() =>
        {
            _queued = false;
            if (!IsVisible || _editing) return;
            _preview.Source = null;
            _message.Show(false);
            _dimensions.Text = "";
            if (_app.Session.Count == 0) return;
            try
            {
                var images = _app.Session.Frames.Select(x => x.Image).ToArray();
                var output = LayoutEngine.Plan(images.Select(x => x.Size).ToArray(), _app.Style).Output(_app.Style.Scale);
                Limits.Output(output);
                _dimensions.Text = $"{output.Width} × {output.Height} px";
                var scroll = _fullSize ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
                _previewScroll.HorizontalScrollBarVisibility = scroll;
                _previewScroll.VerticalScrollBarVisibility = scroll;
                using var bitmap = CompositionEngine.Render(images, _app.Style, _fullSize ? null : new System.Drawing.Size(1700, 1100));
                _preview.Source = ImageFiles.Source(bitmap);
                double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
                _preview.Width = _fullSize ? output.Width / dpi : double.NaN;
                _preview.Height = _fullSize ? output.Height / dpi : double.NaN;
            }
            catch (Exception ex)
            {
                _message.Text = ex is OutOfMemoryException ? "Choose a smaller output scale." : ex.Message;
                _message.Show(true);
                _copy.IsEnabled = _save.IsEnabled = _finish.IsEnabled = false;
            }
        }, DispatcherPriority.Background);
    }

    private void StartEdit(Tool tool)
    {
        if (_app.Session.Selected == null) return;
        _editing = true;
        _edit.Begin(tool);
        RefreshView(false);
    }

    private void EndEditing()
    {
        if (HasDraft) { ShowPendingNotice(); return; }
        _editing = false;
        _edit.Release();
        RefreshView(false);
    }

    internal void ShowPendingNotice() => _edit.ShowPendingNotice();

    internal void CancelDraft()
    {
        _edit.Cancel();
        RefreshButtons();
    }

    internal void ReleasePreview()
    {
        _preview.Source = null;
        _edit.Release();
        _editing = false;
    }

    internal void ClearSession()
    {
        ReleasePreview();
        _regions.ResetList();
    }
}
