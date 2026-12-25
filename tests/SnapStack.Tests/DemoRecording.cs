using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SnapStack.UI;
using static SnapStack.Tests.Program;

namespace SnapStack.Tests;

internal static partial class Interactive
{
    private static bool _record;
    private static int _frameIndex;

    // Capture only our own live WPF client surfaces. Text outside the client is a
    // presentation caption. The UI itself is taken directly from the rendering tree.
    private static void Frame(Window window, int duration, string description, string command)
    {
        var shot = Client(window);
        var surface = new Grid
        {
            Width = 1200, Height = 812, Background = new SolidColorBrush(Color.FromRgb(21, 24, 37))
        };
        var header = Ui.Brand(34);
        header.VerticalAlignment = VerticalAlignment.Top;
        header.HorizontalAlignment = HorizontalAlignment.Left;
        ((TextBlock)header.Children[1]).Foreground = Brushes.White;
        header.Margin = new Thickness(34, 18, 0, 0);
        surface.Children.Add(header);
        var key = Ui.Box(Ui.Text(command, 16, "AccentText", true), "Tint", 9, 7);
        key.Padding = new Thickness(16, 8, 16, 8);
        key.VerticalAlignment = VerticalAlignment.Top;
        key.HorizontalAlignment = HorizontalAlignment.Right;
        key.Margin = new Thickness(0, 17, 34, 0);
        surface.Children.Add(key);
        var picture = new Image
        {
            Source = shot, Stretch = Stretch.Uniform,
            Width = Math.Min(1132, shot.Width * 1.5), Height = Math.Min(668, shot.Height * 1.5),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        surface.Children.Add(picture);
        var caption = new TextBlock
        {
            Text = description, FontFamily = Ui.Font, Foreground = Brushes.White, FontSize = 22,
            FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 20),
            VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center
        };
        surface.Children.Add(caption);
        surface.Measure(new Size(1200, 812));
        surface.Arrange(new Rect(0, 0, 1200, 812));
        surface.UpdateLayout();
        var frame = new RenderTargetBitmap(1200, 812, 96, 96, PixelFormats.Pbgra32);
        frame.Render(surface);
        string name = $"frame-{_frameIndex:D3}";
        WriteFrame(frame, name);
        var list = Path.Combine(_folder, "frames.ffconcat");
        if (_frameIndex == 0) File.WriteAllText(list, "ffconcat version 1.0\n");
        File.AppendAllText(list, FormattableString.Invariant($"file '{name}.png'\nduration {duration / 12d:F6}\n"));
        _frameIndex++;
    }

    private static async Task RecordPaste(System.Drawing.Size expected)
    {
        var document = new RichTextBox
        {
            FontSize = 16, Background = Brushes.White, BorderThickness = new Thickness(0),
            Padding = new Thickness(12), IsReadOnly = false, IsUndoEnabled = false,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        var title = Ui.Text("Review notes", 21, "Text", true);
        var frame = Ui.Box(Ui.GridRows("50 *", title, document), "Surface", 18);
        var pad = new Window
        {
            Title = "Synthetic paste target", Width = 792, Height = 618, Content = frame,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        pad.Show();
        pad.Activate();
        document.Focus();
        await Pause();
        if (_record) Frame(pad, 10, "Paste into your document.", "Ctrl + V");
        using var forms = System.Windows.Forms.Clipboard.GetImage();
        var wpf = Clipboard.GetImage();
        Console.WriteLine($"Windows clients read the clipboard: Forms {forms?.Width}×{forms?.Height}, WPF {wpf?.PixelWidth}×{wpf?.PixelHeight}");
        document.Paste();
        await Pause(300);
        static Image? ImageIn(DependencyObject node)
        {
            if (node is Image found) return found;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                if (ImageIn(VisualTreeHelper.GetChild(node, i)) is { } match) return match;
            return null;
        }
        var image = ImageIn(document);
        Console.WriteLine($"Paste blocks {string.Join(",", document.Document.Blocks.Select(b => b.GetType().Name))}, image {image?.Source?.Width}×{image?.Source?.Height}");
        Shot(pad, "paste-result");
        Check(image?.Source is BitmapSource source && source.PixelWidth == expected.Width &&
            source.PixelHeight == expected.Height, "The document did not receive the expected bitmap.");
        if (_record)
        {
            Frame(pad, 35, "One image, ready to share.", "Pasted");
            File.AppendAllText(Path.Combine(_folder, "frames.ffconcat"), $"file 'frame-{_frameIndex - 1:D3}.png'\n");
        }
        pad.Close();
        Console.WriteLine($"PASS WPF rich-text paste, {_frameIndex} recorded UI frames");
    }
}
