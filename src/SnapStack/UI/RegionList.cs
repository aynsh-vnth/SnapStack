using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static SnapStack.UI.Ui;

namespace SnapStack.UI;

internal sealed class RegionList : ListBox
{
    private readonly Controller _app;
    private readonly bool _compact;
    private readonly Dictionary<RegionFrame, (int Revision, BitmapSource Source)> _thumbs = [];
    private Point _press;
    private int _drag = -1;
    private bool _sync;

    internal RegionList(Controller app, bool compact)
    {
        _app = app;
        _compact = compact;
        Ui.Name(this, "Captured regions");
        Background = Brushes.Transparent;
        BorderThickness = new Thickness(0);
        Padding = new Thickness(0);
        SelectionMode = SelectionMode.Single;
        if (compact)
        {
            var panel = new FrameworkElementFactory(typeof(StackPanel));
            panel.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            ItemsPanel = new ItemsPanelTemplate(panel);
            ScrollViewer.SetHorizontalScrollBarVisibility(this, ScrollBarVisibility.Auto);
            ScrollViewer.SetVerticalScrollBarVisibility(this, ScrollBarVisibility.Disabled);
        }
        else
        {
            ScrollViewer.SetHorizontalScrollBarVisibility(this, ScrollBarVisibility.Disabled);
            ScrollViewer.SetVerticalScrollBarVisibility(this, ScrollBarVisibility.Auto);
        }
        SelectionChanged += (_, _) =>
        {
            if (!_sync && SelectedIndex >= 0) _app.Select(SelectedIndex);
        };
        AllowDrop = true;
        PreviewMouseLeftButtonDown += (_, e) =>
        {
            _press = e.GetPosition(this);
            _drag = Index(e.OriginalSource);
        };
        PreviewMouseLeftButtonUp += (_, _) => _drag = -1;
        PreviewMouseMove += (_, e) =>
        {
            if (_drag < 0 || e.LeftButton != MouseButtonState.Pressed) return;
            var delta = e.GetPosition(this) - _press;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            try { DragDrop.DoDragDrop(this, new DataObject("SnapStack.Region", _drag), DragDropEffects.Move); }
            finally { _drag = -1; }
        };
        DragOver += (_, e) =>
        {
            if (_drag < 0) return;
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        };
        Drop += (_, e) =>
        {
            if (_drag < 0) return;
            int to = Index(e.OriginalSource);
            if (to < 0) to = Items.Count - 1;
            _app.Move(_drag, to);
            e.Handled = true;
        };
        MouseDoubleClick += (_, e) =>
        {
            if (Index(e.OriginalSource) >= 0) _app.Editor();
        };
    }

    private int Index(object source) => source is DependencyObject d &&
        ItemsControl.ContainerFromElement(this, d) is ListBoxItem item ?
        ItemContainerGenerator.IndexFromContainer(item) : -1;

    internal void ResetList()
    {
        _sync = true;
        Items.Clear();
        _thumbs.Clear();
        _sync = false;
    }

    internal void Sync(bool rebuild)
    {
        _sync = true;
        var session = _app.Session;
        bool keyboard = IsKeyboardFocusWithin;
        if (rebuild || Items.Count != session.Count)
        {
            Items.Clear();
            foreach (var frame in _thumbs.Keys.Except(session.Frames).ToArray()) _thumbs.Remove(frame);
            for (int i = 0; i < session.Count; i++)
            {
                var frame = session.Frames[i];
                if (!_thumbs.TryGetValue(frame, out var cached) || cached.Revision != frame.Revision)
                {
                    cached = (frame.Revision, ImageFiles.Source(frame.Image, 160, 100));
                    _thumbs[frame] = cached;
                }
                var image = new Image
                {
                    Source = cached.Source, Width = _compact ? 52 : 63, Height = _compact ? 36 : 50, Stretch = Stretch.Uniform
                };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                var thumb = Box(image, "Canvas", radius: 4);
                string size = $"{frame.Image.Width} × {frame.Image.Height}";
                var index = Text((i + 1).ToString(), 11, "AccentText", true);
                FrameworkElement content;
                if (_compact) content = Row(index.Margin(1, 0, 6), thumb);
                else
                {
                    var name = Text($"Region {i + 1}" + (frame.Edits.Length > 0 ? "  •" : ""), 13, "Text", true);
                    var meta = Column(name, Text(size, 11, "Muted").Margin(0, 3));
                    meta.VerticalAlignment = VerticalAlignment.Center;
                    content = Row(thumb, meta.Margin(10));
                }
                var item = Ui.Name(new ListBoxItem { Content = content, ToolTip = $"Region {i + 1} · {size} px\nDrag to reorder" },
                    $"Region {i + 1}, {size} pixels, {frame.Edits.Length} edits");
                Items.Add(item);
            }
        }
        SelectedIndex = session.SelectedIndex;
        if (SelectedItem is ListBoxItem selection)
        {
            ScrollIntoView(selection);
            if (rebuild && keyboard) selection.Focus();
        }
        _sync = false;
    }
}
