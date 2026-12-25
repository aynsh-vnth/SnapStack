using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using SnapStack.Windows;

namespace SnapStack.UI;

internal static class Ui
{
    internal const string Camera = "\uE722", Plus = "\uE710", Undo = "\uE7A7", Trash = "\uE74D",
        Copy = "\uE8C8", Save = "\uE74E", Edit = "\uE70F", Settings = "\uE713", Close = "\uE711",
        Up = "\uE74A", Down = "\uE74B", Back = "\uE72B", Forward = "\uE72A", Help = "\uE897",
        Check = "\uE73E", Folder = "\uE8E5", Paste = "\uE77F", Stack = "\uE81E",
        Swap = "\uE8AB", More = "\uE712", Cut = "\uE8C6", Shield = "\uEA18", Exit = "\uE7E8";
    internal static readonly string[] Layouts = ["Smart Stack", "Vertical", "Horizontal", "Grid", "Compact", "Compare"];
    internal static readonly string[] Fills = ["Light", "Dark", "Transparent", "Match first pixel", "Custom colour"];
    internal static readonly string[] Markers = ["Dashed", "Zigzag", "Ellipsis"];
    internal static readonly string[] Alignments = ["Start", "Centre", "End"];
    internal static readonly FontFamily Symbols = new("Segoe Fluent Icons, Segoe MDL2 Assets");
    internal static readonly FontFamily Font = new("Segoe UI Variable Text, Segoe UI");
    internal static bool Dark { get; private set; }
    internal static BitmapImage Logo { get; } = new(new Uri("pack://application:,,,/SnapStack;component/logo.png"));

    internal static void SetTheme(ThemeKind theme)
    {
        bool systemDark = false;
        if (theme == ThemeKind.System)
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                systemDark = key?.GetValue("AppsUseLightTheme") is 0;
            }
            catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException) { }
        }
        Dark = theme == ThemeKind.Dark || systemDark;
        var resources = Application.Current.Resources;
        void Set(string key, string light, string dark)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(Dark ? dark : light));
            brush.Freeze();
            resources[key] = brush;
        }
        Set("Base", "#F6F7FA", "#14161C");
        Set("Surface", "#FFFFFF", "#1D2028");
        Set("Canvas", "#ECEEF4", "#101217");
        Set("Raised", "#E4E7F1", "#323644");
        Set("Line", "#DCDFE9", "#383C48");
        Set("Text", "#1B1E2B", "#F3F4FB");
        Set("Muted", "#596176", "#AFB5C7");
        Set("Accent", "#5545CE", "#6052DD");
        Set("AccentText", "#4F3FC2", "#B8B2FF");
        Set("Tint", "#EFEDFF", "#323052");
        Set("Hover", "#136667CF", "#1BFFFFFF");
        Set("FocusRing", "#4930BB", "#9FD5FF");
        Set("Danger", "#B12740", "#FFA1AF");
        Set("Success", "#096952", "#71E1C2");
        foreach (Window window in Application.Current.Windows)
        {
            nint handle = new WindowInteropHelper(window).Handle;
            if (handle != 0) Native.SetTitleBar(handle, Dark);
        }
    }

    internal static Brush Brush(string key) => (Brush)Application.Current.FindResource(key);

    internal static void WindowStyle(Window window, string title, double width, double height)
    {
        window.Title = title;
        window.Icon = Logo;
        window.FontFamily = Font;
        window.FontSize = 13;
        window.SetResourceReference(Control.ForegroundProperty, "Text");
        window.SetResourceReference(Control.BackgroundProperty, "Base");
        window.UseLayoutRounding = true;
        window.SnapsToDevicePixels = true;
        window.Width = Math.Min(width, SystemParameters.WorkArea.Width);
        window.Height = Math.Min(height, SystemParameters.WorkArea.Height);
        window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        window.SourceInitialized += (_, _) => Native.SetTitleBar(new WindowInteropHelper(window).Handle, Dark);
    }

    internal static T Name<T>(T item, string name) where T : FrameworkElement
    {
        AutomationProperties.SetName(item, name);
        return item;
    }

    internal static TextBlock Text(string value, double size = 13, string color = "Text", bool bold = false)
    {
        var text = new TextBlock
        {
            Text = value, FontSize = size, VerticalAlignment = VerticalAlignment.Center,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal
        };
        text.SetResourceReference(TextBlock.ForegroundProperty, color);
        return text;
    }

    internal static TextBlock Body(string title, double size = 13)
    {
        var text = Text(title, size, "Muted");
        text.TextWrapping = TextWrapping.Wrap;
        text.LineHeight = size * 1.45;
        return text;
    }

    internal static TextBlock Glyph(string glyph, double size = 16)
        => new() { Text = glyph, FontSize = size, FontFamily = Symbols, VerticalAlignment = VerticalAlignment.Center };

    internal static Button Button(string text, Action click, string? glyph = null, bool primary = false, string? tip = null)
    {
        var button = new Button { ToolTip = tip ?? text };
        Name(button, text.Length == 0 ? tip ?? "" : text);
        if (glyph == null) button.Content = text;
        else
        {
            var icon = Glyph(glyph, 15);
            if (text.Length > 0)
                button.Content = Row(icon, new TextBlock { Text = text, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            else
            {
                button.Content = icon;
                button.Padding = new Thickness(7, 4, 7, 4);
                button.MinWidth = 32;
            }
        }
        if (primary)
        {
            button.SetResourceReference(Control.BackgroundProperty, "Accent");
            button.SetResourceReference(Control.BorderBrushProperty, "Accent");
            button.Foreground = Brushes.White;
        }
        button.Click += (_, _) => click();
        return button;
    }

    internal static Button IconButton(string glyph, string name, Action click)
    {
        var b = Button("", click, glyph, tip: name);
        b.Background = Brushes.Transparent;
        b.BorderBrush = Brushes.Transparent;
        return b;
    }

    internal static Button Link(string text, Action click, string? glyph = null)
    {
        var b = Button(text, click, glyph);
        b.SetResourceReference(Control.ForegroundProperty, "AccentText");
        b.Background = Brushes.Transparent;
        b.BorderBrush = Brushes.Transparent;
        b.Padding = new Thickness(7, 3, 7, 3);
        return b;
    }

    internal static T Margin<T>(this T control, double left, double top = 0, double right = 0, double bottom = 0)
        where T : FrameworkElement
    {
        control.Margin = new Thickness(left, top, right, bottom);
        return control;
    }

    internal static void Show(this UIElement control, bool show) => control.Visibility = show ? Visibility.Visible : Visibility.Collapsed;

    internal static StackPanel Row(params UIElement[] children) => BuildStack(Orientation.Horizontal, children);
    internal static StackPanel Column(params UIElement[] children) => BuildStack(Orientation.Vertical, children);
    private static StackPanel BuildStack(Orientation direction, params UIElement[] children)
    {
        var panel = new StackPanel { Orientation = direction };
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    internal static DockPanel Split(UIElement left, UIElement right)
    {
        var panel = new DockPanel();
        DockPanel.SetDock(right, Dock.Right);
        panel.Children.Add(right);
        panel.Children.Add(left);
        return panel;
    }

    internal static Grid GridRows(string heights, params UIElement[] children)
    {
        var grid = new Grid();
        foreach (string value in heights.Split(' '))
            grid.RowDefinitions.Add(new RowDefinition { Height = Length(value) });
        for (int i = 0; i < children.Length; i++)
        {
            Grid.SetRow(children[i], i);
            grid.Children.Add(children[i]);
        }
        return grid;
    }

    internal static Grid GridCols(string widths, params UIElement[] children)
    {
        var grid = new Grid();
        foreach (string value in widths.Split(' '))
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = Length(value) });
        for (int i = 0; i < children.Length; i++)
        {
            Grid.SetColumn(children[i], i);
            grid.Children.Add(children[i]);
        }
        return grid;
    }

    private static GridLength Length(string value) => value switch
    {
        "*" => new GridLength(1, GridUnitType.Star),
        "auto" => GridLength.Auto,
        _ => new GridLength(int.Parse(value, System.Globalization.CultureInfo.InvariantCulture))
    };

    internal static Border Box(UIElement? content, string background = "Surface", int padding = 0, int radius = 0, bool outline = false)
    {
        var box = new Border
        {
            Child = content, Padding = new Thickness(padding), CornerRadius = new CornerRadius(radius),
            BorderThickness = new Thickness(outline ? 1 : 0)
        };
        box.SetResourceReference(Border.BackgroundProperty, background);
        box.SetResourceReference(Border.BorderBrushProperty, "Line");
        return box;
    }

    internal static ComboBox Combo(string name, string[] items, int index)
    {
        return Name(new ComboBox { ItemsSource = items, SelectedIndex = index, ToolTip = name }, name);
    }

    internal static CheckBox Toggle(string name, bool check) =>
        Name(new CheckBox { Content = name, IsChecked = check }, name);

    internal static TextBox Input(string name, string value = "", int max = 64) =>
        Name(new TextBox { Text = value, MaxLength = max, ToolTip = name }, name);

    internal static StackPanel Field(string label, FrameworkElement input)
        => Column(Text(label, 12, "Muted", true).Margin(0, 0, 0, 6), input).Margin(0, 0, 0, 13);

    internal static ScrollViewer Scroll(UIElement content) => new()
    {
        Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false
    };

    internal static StackPanel Brand(int size = 28) => Row(
        new Image { Source = Logo, Width = size, Height = size }.Margin(0, 0, 9),
        Text("SnapStack", 17, "Text", true));

    internal static void BringForward(Window window)
    {
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        if (!window.IsVisible) window.Show();
        window.Activate();
        Native.SetForegroundWindow(new WindowInteropHelper(window).Handle);
    }
}
