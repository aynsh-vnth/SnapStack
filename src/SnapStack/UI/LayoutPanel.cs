using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using static SnapStack.UI.Ui;

namespace SnapStack.UI;

internal sealed class LayoutPanel : StackPanel
{
    private readonly Controller _app;
    private readonly List<Button> _tiles = [];
    private readonly ComboBox _background = Combo("Background", Fills, 0);
    private readonly TextBox _color = Input("Custom background", max: 7);
    private readonly ComboBox _align = Combo("Alignment", Alignments, 1);
    private readonly ComboBox _scale = Combo("Output scale", ["10%", "25%", "50%", "75%", "100%", "125%", "150%", "200%"], 4);
    private static readonly int[] Scales = [10, 25, 50, 75, 100, 125, 150, 200];
    private readonly TextBox _padding = Input("Outer padding", max: 3);
    private readonly TextBox _spacing = Input("Region spacing", max: 3);
    private readonly TextBox _radius = Input("Corner radius", max: 2);
    private readonly CheckBox _border = Toggle("Border", false);
    private readonly CheckBox _labels = Toggle("Labels", true);
    private readonly CheckBox _divider = Toggle("Divider", true);
    private readonly ComboBox _compareAxis = Combo("Compare direction", ["Side by side", "Vertical"], 0);
    private readonly TextBox _first = Input("First label");
    private readonly TextBox _second = Input("Second label");
    private readonly StackPanel _compare;
    private readonly FrameworkElement _custom;
    private readonly TextBlock _hint = Body("", 11.5);
    private bool _sync;

    internal LayoutPanel(Controller app)
    {
        _app = app;
        Children.Add(Split(Text("Layout", 15, "Text", true), Link("Reset", () => _app.ChangeStyle(_app.Preferences.Style))).Margin(0, 0, 0, 6));
        var tiles = new UniformGrid { Columns = 2, Rows = 3 };
        string[] shapes =
        [
            "M1,1 H20 V7 H1 Z M1,11 H8 V17 H1 Z M12,11 H20 V17 H12 Z",
            "M2,1 H19 V7 H2 Z M2,11 H19 V17 H2 Z",
            "M1,2 H8 V16 H1 Z M12,2 H19 V16 H12 Z",
            "M1,1 H8 V7 H1 Z M12,1 H19 V7 H12 Z M1,11 H8 V17 H1 Z M12,11 H19 V17 H12 Z",
            "M1,2 H8 V16 H1 Z M11,2 H19 V7 H11 Z M11,10 H19 V16 H11 Z",
            "M1,3 H7 V15 H1 Z M10,0 V18 M13,3 H19 V15 H13 Z"
        ];
        for (int i = 0; i < Layouts.Length; i++)
        {
            int id = i;
            var button = Ui.Button(Layouts[i], () => _app.ChangeStyle(_app.Style with { Layout = (LayoutKind)id }));
            var path = new System.Windows.Shapes.Path
            {
                Data = System.Windows.Media.Geometry.Parse(shapes[i]), StrokeThickness = 1.45,
                HorizontalAlignment = HorizontalAlignment.Center, StrokeLineJoin = PenLineJoin.Round
            };
            path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Muted");
            var label = Text(Layouts[i], 12, "Text", true).Margin(0, 5);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            button.Content = Column(path, label);
            button.Padding = new Thickness(2, 7, 2, 6);
            button.Margin = new Thickness(3);
            _tiles.Add(button);
            tiles.Children.Add(button);
        }
        Children.Add(tiles.Margin(-3, 0, -3, 11));
        var swap = Ui.Button("Swap positions", () => _app.Move(0, 1), Swap);
        _compare = Column(_compareAxis, GridCols("* *", _labels, _divider).Margin(0, 5, 0, 5),
            _first, _second.Margin(0, 6), swap.Margin(0, 7)).Margin(0, 0, 0, 14);
        Children.Add(_compare);
        Children.Add(Field("Background", _background));
        _custom = Field("Hex colour · #RRGGBB", _color);
        Children.Add(_custom);
        Children.Add(Pair("Padding", _padding, "Spacing", _spacing));
        Children.Add(Pair("Alignment", _align, "Scale", _scale));
        _border.VerticalAlignment = VerticalAlignment.Center;
        Children.Add(GridCols("* *", Field("Corners · px", _radius).Margin(0, 0, 6, 0), _border.Margin(6, 21)));
        _padding.ToolTip = "Outer padding, 0–256 px";
        _spacing.ToolTip = "Between regions, 0–128 px";
        _radius.ToolTip = "Corner radius, 0–64 px";
        Children.Add(_hint.Margin(0, 10));
        foreach (var combo in new[] { _background, _align, _scale, _compareAxis })
            combo.SelectionChanged += (_, _) => UpdateStyle();
        foreach (var check in new[] { _labels, _divider, _border })
            check.Click += (_, _) => UpdateStyle();
        foreach (var input in new[] { _padding, _spacing, _radius, _first, _second, _color })
        {
            input.TextChanged += (_, _) => UpdateStyle();
            input.LostKeyboardFocus += (_, _) => Sync();
        }
        Sync();
    }

    private static Grid Pair(string a, Control left, string b, Control right) =>
        GridCols("* *", Field(a, left).Margin(0, 0, 5, 11), Field(b, right).Margin(5, 0, 0, 11));

    private void UpdateStyle()
    {
        if (_sync) return;
        if (!int.TryParse(_padding.Text, out int p) || p is < 0 or > 256 ||
            !int.TryParse(_spacing.Text, out int gap) || gap is < 0 or > 128 ||
            !int.TryParse(_radius.Text, out int r) || r is < 0 or > 64 ||
            (_background.SelectedIndex == 4 && !StyleOptions.IsHex(_color.Text)))
        {
            _hint.Text = "Use padding 0–256, spacing 0–128, corners 0–64 and #RRGGBB.";
            return;
        }
        if (_scale.SelectedIndex < 0) return;
        _app.ChangeStyle(_app.Style with
        {
            Background = (FillKind)_background.SelectedIndex, Alignment = (AlignKind)_align.SelectedIndex,
            ColorHex = _color.Text, Padding = p, Spacing = gap, Radius = r,
            Scale = Scales[_scale.SelectedIndex], Border = _border.IsChecked == true,
            Labels = _labels.IsChecked == true, Divider = _divider.IsChecked == true,
            FirstLabel = _first.Text, SecondLabel = _second.Text, CompareVertical = _compareAxis.SelectedIndex == 1
        });
    }

    internal void Sync()
    {
        _sync = true;
        var s = _app.Style;
        for (int i = 0; i < _tiles.Count; i++)
        {
            var b = _tiles[i];
            bool active = (int)s.Layout == i;
            b.SetResourceReference(Control.BackgroundProperty, active ? "Tint" : "Surface");
            b.SetResourceReference(Control.BorderBrushProperty, active ? "AccentText" : "Line");
            b.BorderThickness = new Thickness(active ? 2 : 1);
            b.IsEnabled = i != 5 || _app.Session.Count == 2;
            b.ToolTip = b.IsEnabled ? Layouts[i] : "Compare needs exactly two regions";
            ToolTipService.SetShowOnDisabled(b, true);
            Ui.Name(b, Layouts[i] + (active ? ", selected" : ""));
        }
        _compare.Show(s.Layout == LayoutKind.Compare);
        _custom.Show(s.Background == FillKind.Custom);
        _first.Show(s.Labels);
        _second.Show(s.Labels);
        _background.SelectedIndex = (int)s.Background;
        _align.SelectedIndex = (int)s.Alignment;
        _scale.SelectedIndex = Array.IndexOf(Scales, s.Scale);
        _border.IsChecked = s.Border;
        _divider.IsChecked = s.Divider;
        _labels.IsChecked = s.Labels;
        _compareAxis.SelectedIndex = s.CompareVertical ? 1 : 0;
        void Set(TextBox input, string value)
        {
            if (!input.IsKeyboardFocused && input.Text != value) input.Text = value;
        }
        Set(_color, s.ColorHex);
        Set(_spacing, s.Spacing.ToString());
        Set(_padding, s.Padding.ToString());
        Set(_radius, s.Radius.ToString());
        Set(_first, s.FirstLabel);
        Set(_second, s.SecondLabel);
        _hint.Text = s.Background == FillKind.Transparent ? "Use PNG for transparency. JPEG uses white." :
            s.Layout == LayoutKind.Compare ? "Labels are centred. Long text is shortened to fit." :
            s.Scale > 100 ? "Enlarging the output can soften text." : "";
        _sync = false;
    }
}
