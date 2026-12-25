using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using SnapStack.Core;
using SnapStack.Windows;

namespace SnapStack.Tests;

internal static partial class Program
{
    private static int _run, _failed;
    private static readonly StyleOptions Plain = new() { Padding = 0, Spacing = 0 };
    private static readonly Rectangle Bounds = new(0, 0, 800, 600);
    private static readonly Size[] Two = [new(100, 50), new(60, 80)];
    private static readonly string Scratch = Path.Combine(Path.GetTempPath(), "SnapStack.Tests-" + Guid.NewGuid().ToString("N"));

    [STAThread]
    private static int Main(string[] args)
    {
        if (args is ["--clipboard-test-replace"]) return ClipboardTest.Run();
        if (args is ["--examples", var path]) { Examples.Write(path); return 0; }
        if (args.Length > 0) return Interactive.Run(args);
        Directory.CreateDirectory(Scratch);
        try
        {
            SelectionTests();
            LayoutTests();
            EditTests();
            SessionTests();
            StorageTests();
            IntegrationTests();
            Console.WriteLine($"{_run - _failed}/{_run} passed, {_failed} failed.");
            return _failed == 0 ? 0 : 1;
        }
        finally { Directory.Delete(Scratch, true); }
    }

    private static void Test(string name, Action run)
    {
        _run++;
        try { run(); Console.WriteLine("PASS " + name); }
        catch (Exception ex)
        {
            _failed++;
            Console.Error.WriteLine($"FAIL {name}: {ex}");
        }
    }

    internal static void Check(bool value, string? reason = null,
        [System.Runtime.CompilerServices.CallerArgumentExpression("value")] string? expression = null,
        [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    {
        if (!value) throw new InvalidOperationException($"{reason ?? expression} (line {line})");
    }

    internal static void Equal<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"Expected {expected}, got {actual}.");
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }

    internal static Bitmap Flat(int w, int h, Color color)
    {
        var bitmap = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bitmap);
        g.Clear(color);
        return bitmap;
    }

    private static Bitmap Coordinates(int w, int h)
    {
        var bitmap = new Bitmap(w, h);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++) bitmap.SetPixel(x, y, Color.FromArgb(x % 256, y % 256, (x + y) % 256));
        return bitmap;
    }

    internal static void Pixel(Bitmap image, int x, int y, Color expected) =>
        Equal(expected.ToArgb(), image.GetPixel(x, y).ToArgb());

    private static void SelectionTests()
    {
        Test("Rectangle normalization and size", () =>
            Equal(new Rectangle(7, 11, 12, 21), Geometry.Selection(new(7, 11), new(19, 32), Bounds)));
        Test("Reverse and mixed drag directions", () =>
        {
            var rect = new Rectangle(14, 5, 24, 15);
            Equal(rect, Geometry.Selection(new(38, 20), new(14, 5), Bounds));
            Equal(rect, Geometry.Selection(new(14, 20), new(38, 5), Bounds));
            Equal(rect, Geometry.Selection(new(38, 5), new(14, 20), Bounds));
        });
        Test("Clamp to boundary, reject outside", () =>
        {
            Equal(Bounds, Geometry.Selection(new(-7, -10), new(999, 699), Bounds));
            Equal(Rectangle.Empty, Geometry.Selection(new(-90, 30), new(-4, 66), Bounds));
        });
        Test("Zero area rejected", () => Check(Geometry.Selection(new(5, 7), new(5, 8), Bounds).IsEmpty));
        Test("One-pixel crop rejected, 2 × 2 accepted", () =>
        {
            Check(Geometry.Selection(new(0, 0), new(1, 7), Bounds).IsEmpty);
            Equal(new Size(2, 2), Geometry.Selection(new(0, 0), new(2, 2), Bounds).Size);
        });
        Test("DPI mapping at 100, 125, 150 and 200 percent", () =>
        {
            foreach (double factor in new[] { 1, 1.25, 1.5, 2 })
            {
                var pixels = Geometry.Scale(new Size(1024, 800), factor);
                Equal(new Point((int)(376 * factor), (int)(224 * factor)), Geometry.Pixel(376, 224, 1024, 800, pixels));
                Equal(new Point(pixels.Width, pixels.Height), Geometry.Pixel(1024, 800, 1024, 800, pixels));
            }
        });
        Test("Negative monitor origin and cross-monitor selection", () =>
        {
            Rectangle wall = new(-1920, -240, 4480, 1680);
            Equal(new Point(1920, 240), Geometry.Relative(Point.Empty, wall));
            Equal(new Point(0, 0), Geometry.Relative(new(-2000, -250), wall));
            Equal(new Rectangle(-20, -10, 30, 50), Geometry.Selection(new(10, 40), new(-20, -10), wall));
        });
        Test("Physical desktop crop has correct bounds, alpha and corners", () =>
        {
            using var image = new Bitmap(120, 90, PixelFormat.Format32bppRgb);
            using (var g = Graphics.FromImage(image)) g.Clear(Color.Green);
            image.SetPixel(11, 10, Color.Purple);
            image.SetPixel(60, 39, Color.Coral);
            using var crop = ScreenCapture.Crop(image, new Rectangle(11, 10, 50, 30));
            Equal(new Size(50, 30), crop.Size);
            Pixel(crop, 0, 0, Color.Purple);
            Pixel(crop, 49, 29, Color.Coral);
            Pixel(crop, 5, 5, Color.Green);
            Throws<InvalidOperationException>(() => ScreenCapture.Crop(image, new Rectangle(-1, 0, 11, 33)));
        });
    }

    private static void LayoutTests()
    {
        Test("Vertical sizes and centered placement", () =>
        {
            var p = LayoutEngine.Plan(Two, new() { Layout = LayoutKind.Vertical, Padding = 10, Spacing = 7 });
            Equal(new Size(120, 157), p.Size);
            Equal(new Rectangle(10, 10, 100, 50), p.Images[0]);
            Equal(new Rectangle(30, 67, 60, 80), p.Images[1]);
        });
        Test("Horizontal sizes and end alignment", () =>
        {
            var p = LayoutEngine.Plan(Two, new() { Layout = LayoutKind.Horizontal, Padding = 5, Spacing = 3, Alignment = AlignKind.End });
            Equal(new Size(173, 90), p.Size);
            Equal(new Point(5, 35), p.Images[0].Location);
            Equal(new Point(108, 5), p.Images[1].Location);
        });
        Test("Balanced grid uses 2 × 2 for four squares", () =>
        {
            var p = LayoutEngine.Plan(Enumerable.Repeat(new Size(50, 50), 4).ToArray(),
                new() { Layout = LayoutKind.Grid, Spacing = 4, Padding = 2 });
            Equal(new Size(108, 108), p.Size);
            Equal(new Point(56, 56), p.Images[3].Location);
        });
        Test("Smart Stack prefers rows of wide items and columns of tall items", () =>
        {
            var p = LayoutEngine.Plan([new(640, 160), new(640, 150)], Plain);
            Equal(new Size(640, 310), p.Size);
            var q = LayoutEngine.Plan([new(100, 410), new(105, 410)], Plain);
            Equal(new Size(205, 410), q.Size);
        });
        Test("Empty and invalid comparison reject composition", () =>
        {
            Throws<InvalidOperationException>(() => LayoutEngine.Plan([], new()));
            Throws<InvalidOperationException>(() => LayoutEngine.Plan([new Size(1, 1)], new() { Layout = LayoutKind.Compare }));
        });
        Test("Aspect ratio and full pixels retained in all six layouts", () =>
        {
            foreach (var layout in Enum.GetValues<LayoutKind>())
            {
                var p = LayoutEngine.Plan(Two, new() { Layout = layout });
                for (int i = 0; i < Two.Length; i++) Equal(Two[i], p.Images[i].Size);
            }
        });
        Test("Output scaling and rounding", () =>
        {
            Equal(new Size(25, 10), Geometry.Scale(new Size(100, 40), .25));
            Equal(new Size(1, 1), Geometry.Scale(new Size(1, 1), .1));
            Equal(new Size(8, 11), Geometry.Scale(new Size(5, 7), 1.5));
            using var source = Flat(200, 100, Color.Blue);
            using var result = CompositionEngine.Render([source], Plain with { Scale = 50 });
            Equal(new Size(100, 50), result.Size);
            Pixel(result, 99, 49, Color.Blue);
            using var thin = Flat(5, 100, Color.Coral);
            using var scaled = CompositionEngine.Render([thin], Plain with { Scale = 25 });
            Equal(new Size(1, 25), scaled.Size);
            Pixel(scaled, 0, 24, Color.Coral);
        });
        Test("Padding, spacing and background pixels", () =>
        {
            using var a = Flat(6, 4, Color.Tomato);
            using var b = Flat(2, 6, Color.Gold);
            var s = new StyleOptions { Layout = LayoutKind.Vertical, Padding = 3, Spacing = 2, Background = FillKind.Custom, ColorHex = "#123456" };
            using var v = CompositionEngine.Render([a, b], s);
            Equal(new Size(12, 18), v.Size);
            Pixel(v, 3, 3, Color.Tomato);
            Pixel(v, 8, 6, Color.Tomato);
            Pixel(v, 3, 7, Color.FromArgb(18, 52, 86));
            Pixel(v, 5, 9, Color.Gold);
            Pixel(v, 11, 17, Color.FromArgb(18, 52, 86));
            using var h = CompositionEngine.Render([a, b], s with { Layout = LayoutKind.Horizontal });
            Pixel(h, 3, 4, Color.Tomato);
            Pixel(h, 11, 3, Color.Gold);
            Pixel(h, 10, 6, Color.FromArgb(18, 52, 86));
        });
        Test("Compare labels, divider and stacked orientation", () =>
        {
            using var a = Flat(210, 100, Color.Red);
            using var b = Flat(200, 110, Color.Green);
            var s = new StyleOptions { Layout = LayoutKind.Compare, Padding = 5, Spacing = 20 };
            var p = LayoutEngine.Plan([a.Size, b.Size], s);
            Equal(new Size(450, 154), p.Size);
            using var output = CompositionEngine.Render([a, b], s);
            Pixel(output, 5, 44, Color.Red);
            Pixel(output, 240, 39, Color.Green);
            Check(output.GetPixel(225, 61) != output.GetPixel(0, 0));
            Check(Enumerable.Range(10, 200).Any(x => output.GetPixel(x, 22) != output.GetPixel(0, 0)));
            using var vertical = CompositionEngine.Render([a, b], s with { CompareVertical = true, Divider = false, Labels = false });
            Equal(new Size(220, 240), vertical.Size);
            Pixel(vertical, 10, 125, Color.Green);
        });
        Test("Transparent, dark, matched and rounded backgrounds", () =>
        {
            using var a = Flat(100, 50, Color.CadetBlue);
            foreach (var mode in new[] { FillKind.Transparent, FillKind.Dark, FillKind.MatchFirst })
            {
                var opts = new StyleOptions { Background = mode, Padding = 2, Radius = 10 };
                using var image = CompositionEngine.Render([a], opts);
                var expected = opts.ResolveColor(Color.CadetBlue);
                Pixel(image, 0, 0, expected);
                Pixel(image, 2, 2, expected);
                Pixel(image, 52, 26, Color.CadetBlue);
            }
        });
        Test("Bounds, order, overlap and determinism across 1,440 seeded plans", () =>
        {
            var random = new Random(7193);
            for (int n = 1; n <= 24; n++)
            for (int trial = 0; trial < 12; trial++)
            {
                var sizes = Enumerable.Range(0, n).Select(_ => new Size(random.Next(1, 700), random.Next(1, 570))).ToArray();
                foreach (var kind in Enum.GetValues<LayoutKind>().Where(x => x != LayoutKind.Compare))
                {
                    var s = new StyleOptions { Layout = kind, Spacing = random.Next(40), Padding = random.Next(60), Alignment = (AlignKind)random.Next(3) };
                    var p = LayoutEngine.Plan(sizes, s);
                    var q = LayoutEngine.Plan(sizes, s);
                    Equal(p.Size, q.Size);
                    var interior = new Rectangle(s.Padding, s.Padding, p.Size.Width - 2 * s.Padding, p.Size.Height - 2 * s.Padding);
                    for (int i = 0; i < n; i++)
                    {
                        var rect = p.Images[i];
                        Equal(rect, q.Images[i]);
                        Equal(sizes[i], rect.Size);
                        Check(interior.Contains(rect));
                        for (int j = 0; j < i; j++)
                        {
                            var previous = p.Images[j];
                            Check(!previous.IntersectsWith(rect));
                            Check(rect.Left >= previous.Right + s.Spacing || rect.Top >= previous.Bottom + s.Spacing,
                                "Order or minimum gap violated.");
                        }
                    }
                }
            }
        });
    }

    private static Edit Cut(int start, int end, Size size, bool vertical = false, MarkerKind marker = MarkerKind.Dashed)
        => Edit.FromDrag(vertical ? Tool.GapVertical : Tool.GapHorizontal, new(start, start), new(end, end), size, marker, Color.Black);

    private static void EditTests()
    {
        Test("Horizontal Gap Cut joins exact pixels with a marked omission", () =>
        {
            using var img = Coordinates(80, 100);
            var gap = Cut(30, 60, img.Size);
            using var result = gap.Render(img);
            Equal(new Size(80, 79), result.Size);
            for (int y = 0; y < result.Height; y++)
            for (int x = 0; x < result.Width; x++)
                if (y < 30 || y >= 39) Pixel(result, x, y, img.GetPixel(x, y < 30 ? y : y + 21));
            Check(result.GetPixel(1, 34).R > 80);
        });
        Test("Vertical and multiple gap removals", () =>
        {
            using var img = Coordinates(100, 100);
            using var first = Cut(60, 30, img.Size, true).Render(img);
            using var second = Cut(10, 40, first.Size).Render(first);
            Equal(new Size(79, 79), second.Size);
            Pixel(second, 29, 9, img.GetPixel(29, 9));
            Pixel(second, 39, 19, img.GetPixel(60, 40));
            Pixel(second, 78, 78, img.GetPixel(99, 99));
        });
        Test("Leading and trailing cuts need no join marker", () =>
        {
            using var img = Coordinates(100, 100);
            using var top = Cut(0, 30, img.Size).Render(img);
            Equal(70, top.Height);
            Pixel(top, 24, 0, img.GetPixel(24, 30));
            using var right = Cut(50, 100, img.Size, true).Render(img);
            Equal(50, right.Width);
            Pixel(right, 49, 90, img.GetPixel(49, 90));
        });
        Test("All omission styles differ in both orientations", () =>
        {
            using var src = Flat(80, 80, Color.Red);
            foreach (bool vertical in new[] { false, true })
            {
                var results = new HashSet<string>();
                foreach (var marker in Enum.GetValues<MarkerKind>())
                {
                    using var image = Cut(20, 50, src.Size, vertical, marker).Render(src);
                    var marks = new List<int>();
                    for (int i = 0; i < 80; i++)
                    for (int j = 20; j < 29; j++) marks.Add((vertical ? image.GetPixel(j, i) : image.GetPixel(i, j)).ToArgb());
                    Check(marks.Distinct().Count() >= 2);
                    results.Add(string.Join(",", marks));
                }
                Equal(3, results.Count);
            }
        });
        Test("Invalid cuts and out-of-bounds masking rejected", () =>
        {
            Size size = new(100, 80);
            Throws<InvalidOperationException>(() => Cut(12, 13, size).ResultSize(size));
            Throws<InvalidOperationException>(() => Cut(0, 80, size).ResultSize(size));
            Throws<InvalidOperationException>(() => new Edit(Tool.Redact, new(90, 70, 15, 15), default, Color.Black).ResultSize(size));
        });
        Test("Opaque redaction, original integrity and exported replacement pixels", () =>
        {
            using var src = Coordinates(75, 60);
            var edit = Edit.FromDrag(Tool.Redact, new(45, 30), new(20, 5), src.Size, default, Color.FromArgb(0, 31, 35, 39));
            using var redacted = edit.Render(src);
            using var output = CompositionEngine.Render([redacted], Plain with { Background = FillKind.Transparent });
            var file = Path.Combine(Scratch, "redacted.png");
            ImageFiles.Write(output, file, ExportKind.Png, false);
            using var read = ImageFiles.Read(file);
            for (int x = 0; x < 75; x++)
            for (int y = 0; y < 60; y++)
                Pixel(read, x, y, edit.Area.Contains(x, y) ? Color.FromArgb(31, 35, 39) : src.GetPixel(x, y));
            Pixel(src, 22, 8, Color.FromArgb(22, 8, 30));
        });
        Test("Redacted corner does not leak via matched background", () =>
        {
            using var src = Flat(30, 30, Color.Magenta);
            using var edited = Edit.FromDrag(Tool.Redact, new(0, 0), new(5, 5), src.Size, default, Color.Black).Render(src);
            using var output = CompositionEngine.Render([edited], new() { Background = FillKind.MatchFirst });
            Pixel(output, 0, 0, Color.Black);
        });
        Test("Outline preserves its centre, annotations flatten and respect boundaries", () =>
        {
            using var original = Flat(200, 120, Color.White);
            var outline = Edit.FromDrag(Tool.Outline, new(10, 10), new(180, 90), original.Size, default, Color.Red);
            using var box = outline.Render(original);
            Pixel(box, 11, 30, Color.Red);
            Pixel(box, 50, 50, Color.White);
            using var arrow = Edit.FromDrag(Tool.Arrow, new(170, 40), new(10, 40), original.Size, default, Color.Blue).Render(original);
            Check(arrow.GetPixel(64, 40).B > arrow.GetPixel(64, 40).R);
            Pixel(arrow, 85, 55, Color.White);
            using var note = Edit.FromDrag(Tool.Label, new(15, 15), new(175, 75), original.Size, default, Color.Black, "Review").Render(original);
            Pixel(note, 17, 17, Color.Black);
            Check(Enumerable.Range(35, 120).Any(x => note.GetPixel(x, 44).R > 100));
            Pixel(original, 11, 30, Color.White);
        });
    }
}
