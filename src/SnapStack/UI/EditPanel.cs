using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using D = System.Drawing;
using static SnapStack.UI.Ui;

namespace SnapStack.UI;

internal sealed class EditPanel
{
    private readonly Controller _app;
    private readonly Action _changed;
    private readonly Image _image = new() { Stretch = Stretch.Fill };
    private readonly Image _result = new() { Stretch = Stretch.Uniform, MaxHeight = 145, StretchDirection = StretchDirection.DownOnly };
    private readonly Grid _surface = new() { Cursor = Cursors.Cross, Background = Brushes.Transparent };
    private readonly Border _selection = new() { IsHitTestVisible = false, HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top, BorderBrush = Brushes.White };
    private readonly TextBlock _title = Text("", 15, "Text", true);
    private readonly TextBlock _prompt = Body("", 12.5);
    private readonly TextBlock _caption = Text("", 12, "Muted", true);
    private readonly TextBlock _error = Body("", 12);
    private readonly TextBlock _size = Text("", 12, "Muted", true);
    private readonly ComboBox _tool = Combo("Edit tool", ["Horizontal Gap Cut", "Vertical Gap Cut", "Solid redaction", "Outline", "Arrow", "Text label"], 0);
    private readonly ComboBox _marker = Combo("Omission indicator", Markers, 0);
    private readonly ComboBox _cover = Combo("Colour", ["Black", "White", "Slate", "Indigo", "Red", "Teal"], 0);
    private readonly TextBox _label = Input("Label text", "Note", 80);
    private readonly D.Color[] _colors = [D.Color.Black, D.Color.White, D.Color.FromArgb(38, 43, 58),
        D.Color.FromArgb(73, 56, 166), D.Color.FromArgb(208, 38, 62), D.Color.FromArgb(5, 108, 102)];
    private readonly TextBox _start = Input("Cut start", max: 5);
    private readonly TextBox _end = Input("Cut end", max: 5);
    private readonly TextBox _left = Input("Left edge", max: 5);
    private readonly TextBox _right = Input("Right edge", max: 5);
    private readonly FrameworkElement _stripFields, _coverField, _labelFields, _rectFields, _previewBox, _textField;
    private readonly Button _apply, _cancel, _reset;
    private D.Point? _anchor;
    private RegionFrame? _frame;
    private int _revision;
    private Edit? _pending;
    private bool _sync, _renderQueued;
    private D.Bitmap? _small;
    internal bool HasDraft => _pending != null || _anchor != null || _invalid;
    private bool _invalid;
    internal FrameworkElement Canvas { get; }
    internal FrameworkElement Controls { get; }
    private Tool ToolKind => (Tool)_tool.SelectedIndex;

    internal EditPanel(Controller app, Action back, Action changed)
    {
        _app = app;
        _changed = changed;
        _surface.Children.Add(_image);
        _surface.Children.Add(_selection);
        var viewport = new Viewbox { Stretch = Stretch.Uniform, Child = _surface, StretchDirection = StretchDirection.DownOnly };
        _surface.MouseLeftButtonDown += (_, e) =>
        {
            if (_frame == null) return;
            _anchor = Pointer(e);
            _surface.CaptureMouse();
            _surface.Focus();
            e.Handled = true;
        };
        _surface.Focusable = true;
        _surface.MouseMove += (_, e) =>
        {
            if (_anchor is not { } start || e.LeftButton != MouseButtonState.Pressed) return;
            SetDraft(start, Pointer(e));
        };
        _surface.MouseLeftButtonUp += (_, e) =>
        {
            if (_anchor is not { } start) return;
            _anchor = null;
            _surface.ReleaseMouseCapture();
            SetDraft(start, Pointer(e));
            e.Handled = true;
        };
        _surface.LostMouseCapture += (_, _) => { _anchor = null; };
        _surface.MouseRightButtonDown += (_, _) => Cancel();
        _apply = Ui.Button("Apply", ApplyPending, Check, true);
        _cancel = Ui.Button("Cancel", Cancel);
        _reset = Link("Reset region", app.ResetEdits, Ui.Undo);
        var header = Split(Row(Ui.Button("Back to layout", back, Back)), _title);
        var footer = Split(_size, Row(_cancel, _apply.Margin(8)));
        Canvas = GridRows("auto * auto", header, viewport.Margin(0, 15, 0, 15), footer).Margin(17, 13, 17, 13);
        _stripFields = GridCols("* *", Field("Start · px", _start).Margin(0, 0, 4, 10), Field("End · px", _end).Margin(4, 0, 0, 10));
        _rectFields = GridCols("* *", Field("Left · px", _left).Margin(0, 0, 4, 10), Field("Right · px", _right).Margin(4, 0, 0, 10));
        _labelFields = Field("Omission indicator", _marker);
        _coverField = Field("Colour", _cover);
        _textField = Field("Label text", _label);
        _previewBox = Box(_result, "Canvas", 6, 6, true);
        _error.SetResourceReference(TextBlock.ForegroundProperty, "Danger");
        var options = Column(Text("Edit region", 15, "Text", true).Margin(0, 3, 0, 12),
            _tool, _prompt.Margin(0, 9, 0, 13), _labelFields, _coverField, _textField, _rectFields, _stripFields,
            _error, _caption.Margin(0, 3, 0, 8), _previewBox, _reset.Margin(0, 10));
        Controls = Scroll(options.Margin(16, 14, 16, 14));
        _tool.SelectionChanged += (_, _) => { if (!_sync) { Cancel(); UpdateOptions(); } };
        _marker.SelectionChanged += (_, _) => Recalculate();
        _cover.SelectionChanged += (_, _) => Recalculate();
        _label.TextChanged += (_, _) => Recalculate();
        foreach (var field in new[] { _start, _end, _left, _right })
            field.TextChanged += (_, _) => Recalculate();
        Ui.Name(_image, "Selected region. Drag over the part to edit or use pixel boundaries.");
        Ui.Name(_result, "Result after editing");
        _selection.Show(false);
    }

    private D.Point Pointer(MouseEventArgs e)
    {
        var p = e.GetPosition(_surface);
        return Core.Geometry.Pixel(p.X, p.Y, _surface.ActualWidth, _surface.ActualHeight, _frame!.Image.Size);
    }

    internal void Begin(Tool tool)
    {
        _sync = true;
        _tool.SelectedIndex = (int)tool;
        _cover.SelectedIndex = tool == Tool.Outline ? 4 : 0;
        _marker.SelectedIndex = (int)_app.Preferences.Marker;
        _sync = false;
        UpdateOptions();
        Sync();
    }

    internal void Sync()
    {
        var selected = _app.Session.Selected;
        if (selected == null) { Release(); return; }
        if (selected != _frame || selected.Revision != _revision)
        {
            Release();
            _frame = selected;
            _revision = selected.Revision;
            var bitmap = _frame.Image;
            _image.Source = ImageFiles.Source(bitmap, 2400, 1600);
            _surface.Width = bitmap.Width;
            _surface.Height = bitmap.Height;
            var ratio = Core.Geometry.Fit(bitmap.Size, 480, 360);
            var size = Core.Geometry.Scale(bitmap.Size, ratio);
            _small = new D.Bitmap(bitmap, size);
            _size.Text = $"{bitmap.Width} × {bitmap.Height} px";
            Cancel();
        }
        _title.Text = $"Region {_app.Session.SelectedIndex + 1}";
        _reset.IsEnabled = _frame.Edits.Length > 0;
    }

    private void UpdateOptions()
    {
        bool strip = ToolKind is Tool.GapHorizontal or Tool.GapVertical;
        _labelFields.Show(strip);
        _coverField.Show(!strip);
        _rectFields.Show(!strip);
        _textField.Show(ToolKind == Tool.Label);
        _prompt.Text = ToolKind switch
        {
            Tool.GapHorizontal => "Drag over the rows to remove. A separator marks the join.",
            Tool.GapVertical => "Drag over the columns to remove. A separator marks the join.",
            Tool.Redact => "Drag over private content. Start and End set the top and bottom edges. Apply to flatten the cover on export.",
            Tool.Outline => "Drag a box around a detail. For privacy, use Solid redaction.",
            Tool.Arrow => "Drag towards the detail you want to point out. For privacy, use Solid redaction.",
            _ => "Draw a box for your text. Widen it if the label is shortened."
        };
    }

    private void Recalculate()
    {
        if (_sync || _frame == null) return;
        if (string.IsNullOrEmpty(_start.Text) && string.IsNullOrEmpty(_end.Text) &&
            string.IsNullOrEmpty(_left.Text) && string.IsNullOrEmpty(_right.Text)) { Cancel(); return; }
        int left = 0, right = _frame.Image.Width;
        if (!int.TryParse(_start.Text, out int start) || !int.TryParse(_end.Text, out int end) ||
            (ToolKind is not (Tool.GapHorizontal or Tool.GapVertical) && (!int.TryParse(_left.Text, out left) || !int.TryParse(_right.Text, out right))))
        {
            Invalid("Enter the pixel boundaries.");
            return;
        }
        int limit = ToolKind == Tool.GapVertical ? _frame.Image.Width : _frame.Image.Height;
        if (start < 0 || end > limit || end <= start || left < 0 || right > _frame.Image.Width || left >= right)
        {
            Invalid("Use increasing edges inside the image.");
            return;
        }
        if (ToolKind == Tool.Arrow && _pending is { } arrow)
        {
            if (arrow.ReverseX) (left, right) = (right, left);
            if (arrow.ReverseY) (start, end) = (end, start);
        }
        SetDraft(ToolKind == Tool.GapVertical ? new(start, 0) : new(left, start),
            ToolKind == Tool.GapVertical ? new(end, 0) : new(right, end), false);
    }

    private void Invalid(string reason)
    {
        _invalid = true;
        _pending = null;
        _error.Text = reason;
        _apply.IsEnabled = false;
        _cancel.IsEnabled = true;
        _selection.Show(false);
        _result.Source = null;
        _caption.Text = "Preview";
        _changed();
    }

    private void SetDraft(D.Point from, D.Point to, bool writeFields = true)
    {
        if (_frame == null) return;
        var op = Core.Edit.FromDrag(ToolKind, from, to, _frame.Image.Size,
            (MarkerKind)_marker.SelectedIndex, _colors[_cover.SelectedIndex], _label.Text);
        D.Size size;
        try { size = op.ResultSize(_frame.Image.Size); }
        catch (InvalidOperationException ex) { Invalid(ex.Message); return; }
        _invalid = false;
        _error.Text = "";
        _pending = op;
        _apply.IsEnabled = _cancel.IsEnabled = true;
        var r = op.Area;
        bool redaction = ToolKind == Tool.Redact;
        _selection.Show(true);
        _selection.Width = r.Width;
        _selection.Height = r.Height;
        _selection.Margin = new Thickness(r.Left, r.Top, 0, 0);
        _selection.Background = new SolidColorBrush(redaction
            ? Color.FromRgb(op.Cover.R, op.Cover.G, op.Cover.B) : Color.FromArgb(155, 213, 61, 97));
        _selection.BorderThickness = new Thickness(op.IsCut ? 1 : 0);
        if (!redaction && !op.IsCut)
        {
            var layerSize = Core.Geometry.Scale(r.Size, Core.Geometry.Fit(r.Size, 1200, 800));
            using var layer = new D.Bitmap(layerSize.Width, layerSize.Height);
            using (var g = D.Graphics.FromImage(layer))
            {
                g.ScaleTransform((float)layer.Width / r.Width, (float)layer.Height / r.Height);
                (op with { Area = new D.Rectangle(D.Point.Empty, r.Size) }).DrawAnnotation(g);
            }
            _selection.Background = new ImageBrush(ImageFiles.Source(layer));
        }
        if (writeFields)
        {
            _sync = true;
            bool vertical = ToolKind == Tool.GapVertical;
            _start.Text = (vertical ? r.Left : r.Top).ToString();
            _end.Text = (vertical ? r.Right : r.Bottom).ToString();
            _left.Text = r.Left.ToString();
            _right.Text = r.Right.ToString();
            _sync = false;
        }
        _caption.Text = $"Preview · {size.Width} × {size.Height} px";
        _changed();
        QueuePreview();
    }

    private void QueuePreview()
    {
        if (_renderQueued) return;
        _renderQueued = true;
        _image.Dispatcher.InvokeAsync(() =>
        {
            _renderQueued = false;
            if (_pending is not { } edit || _frame == null || _small == null) return;
            var area = edit.Area;
            var source = _frame.Image;
            D.Point Map(int x, int y) => Core.Geometry.Pixel(x, y, source.Width, source.Height, _small.Size);
            var reduced = Core.Edit.FromDrag(edit.Tool, Map(area.Left, area.Top), Map(area.Right, area.Bottom),
                _small.Size, edit.Marker, edit.Cover, edit.Label) with { ReverseX = edit.ReverseX, ReverseY = edit.ReverseY };
            try
            {
                using var result = reduced.Render(_small);
                _result.Source = ImageFiles.Source(result);
            }
            catch (InvalidOperationException)
            {
                _result.Source = ImageFiles.Source(_small);
                _caption.Text = "Edit is smaller than preview";
            }
        }, DispatcherPriority.Render);
    }

    internal void ApplyPending()
    {
        if (_pending is { } action) _app.Apply(action);
    }

    internal void ShowPendingNotice() => _error.Text = "Apply or cancel the current selection first.";

    internal void Cancel()
    {
        _sync = true;
        _pending = null;
        _invalid = false;
        _anchor = null;
        _selection.Show(false);
        _selection.Background = null;
        _error.Text = "";
        _caption.Text = "Preview";
        _apply.IsEnabled = _cancel.IsEnabled = false;
        _start.Text = _end.Text = _left.Text = _right.Text = "";
        _result.Source = _small == null ? null : ImageFiles.Source(_small);
        _sync = false;
        _changed();
    }

    internal void Release()
    {
        _small?.Dispose();
        _small = null;
        _image.Source = _result.Source = null;
        _frame = null;
        _label.Text = "Note";
        Cancel();
    }
}
