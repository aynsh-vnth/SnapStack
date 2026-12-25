using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using SnapStack.Core;

namespace SnapStack.Tests;

internal static partial class Program
{
    private static void SessionTests()
    {
        Test("Add, select, reorder and undo preserve identity", () =>
        {
            using var session = new CaptureSession();
            foreach (var color in new[] { Color.Red, Color.Green, Color.Blue }) session.Add(Flat(4, 4, color));
            var first = session.Frames[0];
            session.Move(0, 2);
            Equal(first, session.Selected);
            Pixel(session.Frames[0].Image, 0, 0, Color.Green);
            Check(session.Undo());
            Equal(0, session.SelectedIndex);
            Equal(first, session.Selected);
            Check(session.Undo());
            Equal(2, session.Count);
            session.Move(2, -1);
            Equal(2, session.Count);
        });
        Test("Remove and undo from empty session, then clear", () =>
        {
            using var session = new CaptureSession();
            session.Add(Flat(8, 10, Color.Red));
            session.Remove(0);
            Equal(-1, session.SelectedIndex);
            Equal(0, session.Count);
            Check(session.Undo());
            Equal(80L, session.Pixels);
            Pixel(session.Selected!.Image, 0, 0, Color.Red);
            session.Clear();
            Check(!session.Undo());
            Equal(0L, session.Pixels);
        });
        Test("Non-destructive cut, cover, reset and nested undo", () =>
        {
            using var session = new CaptureSession();
            session.Add(Coordinates(100, 60));
            var f = session.Selected!;
            session.Apply(Cut(20, 50, f.Image.Size, true));
            session.Apply(Edit.FromDrag(Tool.Redact, new(2, 2), new(20, 50), f.Image.Size, default, Color.Black));
            Pixel(f.Image, 6, 9, Color.Black);
            Check(f.Image.Width == 79 && f.Original.Width == 100);
            session.Reset();
            Check(ReferenceEquals(f.Original, f.Image));
            session.Undo();
            Pixel(f.Image, 6, 9, Color.Black);
            session.Undo();
            Pixel(f.Image, 6, 9, f.Original.GetPixel(6, 9));
            Equal(79, f.Image.Width);
            session.Undo();
            Equal(100, f.Image.Width);
        });
        Test("Undo after conflicting selection changes", () =>
        {
            using var session = new CaptureSession();
            session.Add(Flat(10, 15, Color.Blue));
            var old = session.Selected;
            session.Add(Flat(10, 15, Color.Green));
            session.Select(0);
            session.Apply(Cut(0, 4, old!.Image.Size));
            session.Remove(0);
            session.Add(Flat(5, 5, Color.Red));
            Check(session.Undo() && session.Undo() && session.Undo());
            Equal(old, session.Selected);
            Equal(15, old.Image.Height);
        });
        Test("Bounded history and 24-region limit", () =>
        {
            using var session = new CaptureSession();
            for (int i = 0; i < Limits.MaxItems; i++) session.Add(Flat(2, 2, Color.Teal));
            using var extra = Flat(3, 3, Color.White);
            Throws<InvalidOperationException>(() => session.Add(extra));
            for (int i = 0; i < 80; i++) session.Move(0, 1);
            int steps = 0;
            while (session.Undo()) steps++;
            Equal(64, steps);
            Equal(24, session.Count);
        });
        Test("Repeated session clearing releases all ownership", () =>
        {
            using var session = new CaptureSession();
            for (int loop = 0; loop < 150; loop++)
            {
                session.Add(Flat(80, 70, Color.Teal));
                session.Apply(Cut(10, 40, session.Selected!.Image.Size));
                session.Remove(0);
                session.Clear();
                Check(!session.Undo() && session.Selected == null);
            }
        });
    }

    private static void StorageTests()
    {
        Test("Local preferences round-trip without duplicate writes", () =>
        {
            var folder = Path.Combine(Scratch, "settings");
            var file = Path.Combine(folder, "settings.json");
            var s = new SettingsStore(folder);
            var value = new Preferences
            {
                Shortcut = "Ctrl+Alt+K", Style = new() { Layout = LayoutKind.Compact, Spacing = 23, Padding = 0, Background = FillKind.Custom, ColorHex = "#007744" },
                Theme = ThemeKind.Dark, Format = ExportKind.Jpeg, Welcomed = true,
                Marker = MarkerKind.Ellipsis, CopyOnFinish = false, Notify = false
            };
            s.Save(value);
            Equal(value, new SettingsStore(folder).Load());
            var firstWrite = File.GetLastWriteTimeUtc(file);
            s.Save(value);
            Equal(firstWrite, File.GetLastWriteTimeUtc(file));
            Equal(1, Directory.GetFiles(folder).Length);
        });
        Test("Invalid JSON recovery and backup", () =>
        {
            var dir = Directory.CreateDirectory(Path.Combine(Scratch, "broken")).FullName;
            string file = Path.Combine(dir, "settings.json");
            File.WriteAllText(file, "{ broken");
            var s = new SettingsStore(dir);
            Equal(new Preferences(), s.Load());
            Check(s.Recovered);
            s.Save(new Preferences());
            Check(File.Exists(file + ".invalid"));
            Equal(new Preferences(), new SettingsStore(dir).Load());
        });
        Test("Missing, null, future and out-of-range preferences", () =>
        {
            var dir = Directory.CreateDirectory(Path.Combine(Scratch, "invalid")).FullName;
            var s = new SettingsStore(dir);
            Equal(new Preferences(), s.Load());
            var path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, "{\"Style\":null,\"Shortcut\":null}");
            Equal(new Preferences(), s.Load());
            File.WriteAllText(path, "{\"Style\":{\"Spacing\":-99,\"Padding\":9999,\"ColorHex\":\"invalid\"},\"Theme\":\"Dark\"}");
            var recovered = s.Load();
            Equal(0, recovered.Style.Spacing);
            Equal(256, recovered.Style.Padding);
            Equal("#FFFFFF", recovered.Style.ColorHex);
            File.WriteAllText(path, "{\"Theme\":\"Discontinued\"}");
            Equal(new Preferences(), s.Load());
        });
        Test("Shortcut parsing validates modifiers and keys", () =>
        {
            foreach (string valid in new[] { "Ctrl+Shift+Space", "Ctrl+Alt+7", "Win+J", "Alt+F8" })
            {
                Check(Hotkey.TryParse(valid, out var h));
                Equal(valid, h.ToString());
            }
            foreach (string invalid in new[] { "Shift+S", "A", "Ctrl+Ctrl+F", "F12", "Ctrl+F12", "Ctrl+A,B", "Ctrl+999", "Win+" })
                Check(!Hotkey.TryParse(invalid, out _), invalid);
        });
        Test("Filename generation respects local timestamp and format", () =>
        {
            DateTime now = new(2026, 4, 5, 6, 7, 8);
            Equal("SnapStack_2026-04-05_06-07-08.png", ImageFiles.FileName(now, ExportKind.Png));
            Equal("SnapStack_2026-04-05_06-07-08.jpg", ImageFiles.FileName(now, ExportKind.Jpeg));
        });
        Test("Save as PNG, JPEG, BMP import and no leaked file handles", () =>
        {
            using var image = Flat(75, 30, Color.FromArgb(120, 44, 89));
            foreach (var ext in new[] { "png", "jpg", "bmp" })
            {
                string path = Path.Combine(Scratch, "import." + ext);
                if (ext == "bmp") image.Save(path, ImageFormat.Bmp);
                else ImageFiles.Write(image, path, ext == "png" ? ExportKind.Png : ExportKind.Jpeg, false);
                using var imported = ImageFiles.Read(path);
                Equal(image.Size, imported.Size);
                var pixel = imported.GetPixel(40, 14);
                Check(Math.Abs(pixel.R - 120) <= 3 && Math.Abs(pixel.G - 44) <= 3 && Math.Abs(pixel.B - 89) <= 3 && pixel.A == 255);
                File.Delete(path);
            }
        });
        Test("Transparent PNG preserved and JPEG flattened onto white", () =>
        {
            using var clear = Flat(80, 80, Color.FromArgb(0, 0, 0, 0));
            string png = Path.Combine(Scratch, "clear.png"), jpg = Path.Combine(Scratch, "clear.jpg");
            ImageFiles.Write(clear, png, ExportKind.Png, false);
            ImageFiles.Write(clear, jpg, ExportKind.Jpeg, false);
            using var a = ImageFiles.Read(png);
            using var b = ImageFiles.Read(jpg);
            Equal((byte)0, a.GetPixel(5, 5).A);
            Pixel(b, 5, 5, Color.White);
        });
        Test("No silent overwrite and atomic replacement on consent", () =>
        {
            string path = Path.Combine(Scratch, "exists.png");
            File.WriteAllText(path, "preserve");
            using var image = Flat(3, 7, Color.White);
            Throws<IOException>(() => ImageFiles.Write(image, path, ExportKind.Png, false));
            Equal("preserve", File.ReadAllText(path));
            ImageFiles.Write(image, path, ExportKind.Png, true);
            using var independent = new Bitmap(path);
            Equal(image.Size, independent.Size);
            Equal(0, Directory.GetFiles(Scratch, "*.tmp").Length);
        });
        Test("Corrupt image and unsupported format refused", () =>
        {
            using var data = new MemoryStream([0, 1, 2, 3, 4, 5]);
            try { using var invalid = ImageFiles.Decode(data); }
            catch (Exception ex) when (ex is NotSupportedException or FileFormatException or InvalidDataException) { return; }
            throw new InvalidOperationException("Bad image accepted.");
        });
        Test("Source, output, desktop and aggregate memory guards use 64-bit arithmetic", () =>
        {
            Limits.Source(new Size(4000, 4000));
            Limits.Output(new Size(4000, 6000));
            Limits.Session(24, 32_000_000);
            Throws<InvalidOperationException>(() => Limits.Source(new Size(4001, 4000)));
            Throws<InvalidOperationException>(() => Limits.Output(new Size(4000, 6001)));
            Throws<InvalidOperationException>(() => Limits.Output(new Size(16385, 1)));
            Throws<InvalidOperationException>(() => Limits.Source(new Size(-1, 2)));
            Throws<InvalidOperationException>(() => Limits.Desktop(new Size(8192, 4096)));
            Throws<InvalidOperationException>(() => Limits.Session(2, 32_000_001));
            Equal(10_000_000_000L, Limits.Pixels(new Size(100_000, 100_000)));
            var tooWide = LayoutEngine.Plan([new(14000, 100), new(14000, 50)], Plain with { Layout = LayoutKind.Horizontal });
            Throws<InvalidOperationException>(() => Limits.Output(tooWide.Output(100)));
            Limits.Output(tooWide.Output(50));
        });
    }

    private static void IntegrationTests()
    {
        Test("Repeated disposable bitmap pipeline keeps GDI handles bounded", () =>
        {
            using var process = Process.GetCurrentProcess();
            uint initial = GetGuiResources(process.Handle, 0);
            for (int i = 0; i < 60; i++)
            {
                using var session = new CaptureSession();
                session.Add(Flat(360, 138, Color.SeaGreen));
                session.Add(Flat(360, 186, Color.SlateBlue));
                session.Apply(Cut(30, 100, session.Selected!.Image.Size));
                using var output = CompositionEngine.Render(session.Frames.Select(f => f.Image).ToArray(),
                    new() { Radius = 4, Border = true });
                using var white = ImageFiles.Opaque(output);
                Equal(white.Size, output.Size);
            }
            uint final = GetGuiResources(process.Handle, 0);
            Check(final <= initial + 8, "Retained GDI handles grew across sessions");
            Console.WriteLine($"GDI handle count across 60 sessions: {initial} to {final}.");
        });
        Test("Mixed session, edit, layout, save, reopen, undo and clear", () =>
        {
            using var session = new CaptureSession();
            using var source = Samples.Code();
            string file = Path.Combine(Scratch, "code.png");
            ImageFiles.Write(source, file, ExportKind.Png, false);
            session.Add(ImageFiles.Read(file));
            session.Add(Samples.Error());
            session.Add(Samples.Conversation());
            session.Apply(Cut(76, 228, session.Selected!.Image.Size));
            session.Apply(Edit.FromDrag(Tool.Redact, new(0, 0), new(45, 25), session.Selected.Image.Size, default, Color.Black));
            session.Move(2, 0);
            foreach (LayoutKind layout in Enum.GetValues<LayoutKind>().Where(x => x != LayoutKind.Compare))
            {
                var opts = new StyleOptions { Layout = layout, Border = true, Padding = 17, Spacing = 21 };
                var sources = session.Frames.Select(f => f.Image).ToArray();
                var plan = LayoutEngine.Plan(sources.Select(x => x.Size).ToArray(), opts);
                using var output = CompositionEngine.Render(sources, opts);
                string target = Path.Combine(Scratch, layout + ".png");
                ImageFiles.Write(output, target, ExportKind.Png, false);
                using var reopened = ImageFiles.Read(target);
                Equal(output.Size, reopened.Size);
                Pixel(reopened, plan.Images[0].X + 9, plan.Images[0].Y + 4, Color.Black);
            }
            Check(session.Undo() && session.Undo() && session.Undo());
            Equal(304, session.Selected!.Image.Height);
            session.Clear();
            Equal(0, session.Count);
        });
        Test("Thumbnail sizing and WPF pixel round trip", () =>
        {
            using var original = Coordinates(128, 80);
            var small = ImageFiles.Source(original, 64, 60);
            Equal(64, small.PixelWidth);
            Equal(40, small.PixelHeight);
            Check(small.IsFrozen);
            using var copy = ImageFiles.ToBitmap(ImageFiles.Source(original));
            Pixel(copy, 99, 52, original.GetPixel(99, 52));
        });
        Test("Timing of local three-region composition", () =>
        {
            using var a = Samples.Code();
            using var b = Samples.Error();
            using var c = Samples.Conversation();
            using var warm = CompositionEngine.Render([a, b, c], new());
            var times = new double[21];
            for (int i = 0; i < times.Length; i++)
            {
                var watch = Stopwatch.StartNew();
                using var result = CompositionEngine.Render([a, b, c], new());
                times[i] = watch.Elapsed.TotalMilliseconds;
                Equal(warm.Size, result.Size);
            }
            Array.Sort(times);
            Console.WriteLine($"Measured {warm.Width}×{warm.Height} render, n=21: median {times[10]:F2} ms, p95 {times[19]:F2} ms.");
        });
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetGuiResources(nint process, uint flags);
}
