using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using SnapStack.Core;
using SnapStack.UI;
using SnapStack.Windows;
using static SnapStack.Tests.Program;
using D = System.Drawing;

namespace SnapStack.Tests;

internal static partial class Interactive
{
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint hwnd, out Rect32 rect);
    [DllImport("user32.dll")] private static extern bool ClientToScreen(nint hwnd, ref D.Point point);
    [DllImport("user32.dll")] private static extern nint WindowFromPoint(D.Point point);
    [DllImport("user32.dll")] private static extern nint GetWindow(nint hwnd, uint command);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out Rect32 rect);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern bool PostMessage(nint hwnd, uint msg, nint w, nint l);
    [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, nuint extra);
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    private struct Rect32 { internal int Left, Top, Right, Bottom; }

    private static Process? _fixture;
    private static nint _fixtureWindow;
    private static D.Rectangle _safe;
    private static int _freezes;
    private const int Inset = 24;

    private static int Surface(string kind, int owner)
    {
        using var parent = Process.GetProcessById(owner);
        var app = new Application();
        using var sample = kind switch
        {
            "code" => Samples.Code(),
            "error" => Samples.Error(),
            _ => Samples.Conversation()
        };
        var window = new Window
        {
            Title = "SnapStack synthetic fixture " + kind,
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.Manual, Left = 85, Top = 72, Width = 868, Height = 520,
            ShowInTaskbar = true, Topmost = true, UseLayoutRounding = true, SnapsToDevicePixels = true,
            Background = new SolidColorBrush(Color.FromRgb(231, 235, 245))
        };
        var body = new Grid();
        var title = new TextBlock
        {
            Text = kind switch { "code" => "Editor    /    totals.js", "error" => "Console    /    Checkout", _ => "Messages    /    Design review" },
            FontFamily = new FontFamily("Segoe UI"), FontSize = 20, FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(38, 42, 65)), Margin = new Thickness(104, 64, 0, 0)
        };
        body.Children.Add(title);
        var panel = new Image
        {
            Source = ImageFiles.Source(sample), Width = sample.Width, Height = sample.Height, Stretch = Stretch.Fill,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(104, 116, 0, 0)
        };
        body.Children.Add(panel);
        window.Content = body;
        window.ContentRendered += async (_, _) =>
        {
            window.Activate();
            window.Focus();
            Console.WriteLine(new WindowInteropHelper(window).Handle.ToInt64());
            await parent.WaitForExitAsync();
            if (window.IsVisible) window.Close();
        };
        return app.Run(window);
    }

    private static async Task OpenSurface(string kind)
    {
        var start = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true
        };
        start.ArgumentList.Add("--test-surface");
        start.ArgumentList.Add(kind);
        start.ArgumentList.Add(Environment.ProcessId.ToString());
        _fixture = Process.Start(start)!;
        string value = await _fixture.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(18)) ?? "";
        _fixtureWindow = (nint)long.Parse(value);
        bool foreground = Native.SetForegroundWindow(_fixtureWindow);
        await Pause(550);
        if (GetForegroundWindow() != _fixtureWindow)
        {
            Console.WriteLine($"Focus request {foreground}, fixture visible {IsWindowVisible(_fixtureWindow)}, running {!_fixture.HasExited}, desktop active {GetForegroundWindow() != 0}.");
            System.Windows.Automation.AutomationElement.FromHandle(_fixtureWindow).SetFocus();
            await Pause(200);
        }
        _safe = GuardedArea();
    }

    private static void CloseSurface()
    {
        if (_fixture != null)
        {
            if (!_fixture.HasExited && _fixtureWindow != 0)
                PostMessage(_fixtureWindow, 0x0010, 0, 0);
            _fixture.Dispose();
        }
        _fixtureWindow = 0;
        _fixture = null;
    }

    // The capture dependency returns only the inside of a freshly launched opaque
    // synthetic fixture. Abort before any screen read on focus loss or overlap.
    private static D.Rectangle GuardedArea()
    {
        nint hwnd = _fixtureWindow;
        Check(hwnd != 0 && _fixture is { HasExited: false } && IsWindowVisible(hwnd), "Fixture unavailable. No screen read.");
        Check(GetForegroundWindow() == hwnd, "Synthetic window is not in front. No screen read.");
        Check(GetWindowThreadProcessId(hwnd, out uint pid) != 0 && pid == _fixture!.Id, "Wrong fixture. No screen read.");
        Check(GetClientRect(hwnd, out var client));
        var origin = D.Point.Empty;
        Check(ClientToScreen(hwnd, ref origin));
        var rect = new D.Rectangle(origin.X + Inset, origin.Y + Inset, client.Right - 2 * Inset, client.Bottom - 2 * Inset);
        Check(rect.Size == new D.Size(820, 472) && Native.Desktop.Contains(rect),
            "Interactive fixture requires 100% scaling and at least 960 × 600.");
        for (var other = GetWindow(hwnd, 3); other != 0; other = GetWindow(other, 3))
        {
            if (IsWindowVisible(other) && GetWindowRect(other, out var above) &&
                rect.IntersectsWith(D.Rectangle.FromLTRB(above.Left, above.Top, above.Right, above.Bottom)))
                throw new InvalidOperationException("Another surface covers the fixture. No screen read.");
        }
        for (int y = rect.Top; y < rect.Bottom; y += 42)
        for (int x = rect.Left; x < rect.Right; x += 41)
            Check(WindowFromPoint(new D.Point(x, y)) == hwnd, "Fixture obscured. No screen read.");
        return rect;
    }

    private static D.Rectangle CaptureBounds()
    {
        var safe = GuardedArea();
        Check(safe == _safe);
        _freezes++;
        return safe;
    }

    private static void SendShortcut()
    {
        GuardedArea();
        foreach (int key in new[] { 0x11, 0x10, 0x12, 0x5B, 0x5C, 0x20 })
            Check(GetAsyncKeyState(key) >= 0, "A modifier is already pressed.");
        // Only the registered chord is sent, while the owned fixture has focus.
        byte[] chord = [0x11, 0x10, 0x20];
        foreach (byte key in chord) keybd_event(key, 0, 0, 0);
        foreach (byte key in chord.Reverse()) keybd_event(key, 0, 2, 0);
    }

    private static async Task Drag(SelectionOverlay overlay, D.Point start, D.Point end, string? shot)
    {
        var hwnd = new WindowInteropHelper(overlay).Handle;
        var p = D.Point.Empty;
        Check(ClientToScreen(hwnd, ref p));
        Equal(_safe.Location, p);
        Check(GetClientRect(hwnd, out var bounds));
        Equal(_safe.Width, bounds.Right);
        Equal(_safe.Height, bounds.Bottom);
        void Position(D.Point point)
        {
            Check(GetForegroundWindow() == hwnd, "Overlay lost focus.");
            if (!SetCursorPos(_safe.X + point.X, _safe.Y + point.Y))
                throw new InvalidOperationException("Cursor positioning unavailable, Windows error " + Marshal.GetLastWin32Error());
        }
        static nint Pack(D.Point point) => point.X | (point.Y << 16);
        Position(start);
        await Pause(120);
        string instruction = _app.Session.Count == 0 ? "Select the code you need." : "Switch windows and select the error.";
        if (_record && _frameIndex < 80) Frame(overlay, 8, instruction, "Ctrl + Shift + Space");
        Check(PostMessage(hwnd, 0x0201, 1, Pack(start)));
        await Pause(90);
        Check(overlay.IsMouseCaptured, "Overlay did not start dragging.");
        if (_record && _frameIndex < 80)
        {
            for (int i = 1; i < 22; i++)
            {
                double t = (1 - Math.Cos(i * Math.PI / 22)) / 2;
                var point = new D.Point(start.X + (int)Math.Round((end.X - start.X) * t),
                    start.Y + (int)Math.Round((end.Y - start.Y) * t));
                Position(point);
                Check(PostMessage(hwnd, 0x0200, 1, Pack(point)));
                await Pause(35);
                Frame(overlay, 1, instruction, "Drag to select");
            }
        }
        Position(end);
        Check(PostMessage(hwnd, 0x0200, 1, Pack(end)));
        await Pause(80);
        if (shot != null) Shot(overlay, shot);
        if (_record && _frameIndex < 80) Frame(overlay, 7, instruction, "Release to add");
        Check(PostMessage(hwnd, 0x0202, 0, Pack(end)));
        await Until(() => !_app.Capturing, "drag completion");
        await Pause();
    }

    private static async Task CaptureOne(string kind, bool reverse, bool cancel = false)
    {
        int before = _app.Session.Count;
        await OpenSurface(kind);
        try
        {
            SendShortcut();
            await Until(() => Application.Current.Windows.OfType<SelectionOverlay>().Any(w => w.IsVisible), "global shortcut");
            var overlay = Current<SelectionOverlay>();
            await Pause();
            if (cancel)
            {
                var hwnd = new WindowInteropHelper(overlay).Handle;
                Check(PostMessage(hwnd, 0x0100, 0x1B, 1));
                Check(PostMessage(hwnd, 0x0101, 0x1B, 1));
                await Until(() => !_app.Capturing, "Escape cancellation");
                Equal(before, _app.Session.Count);
                return;
            }
            using var expected = kind switch { "code" => Samples.Code(), "error" => Samples.Error(), _ => Samples.Conversation() };
            D.Point start = new(80, 92), end = new(80 + expected.Width, 92 + expected.Height);
            await Drag(overlay, reverse ? end : start, reverse ? start : end, "selection-" + kind);
            Equal(before + 1, _app.Session.Count);
            var captured = _app.Session.Selected!.Image;
            Equal(expected.Size, captured.Size);
            int differences = 0;
            for (int y = 0; y < expected.Height; y++)
            for (int x = 0; x < expected.Width; x++)
                if (expected.GetPixel(x, y).ToArgb() != captured.GetPixel(x, y).ToArgb()) differences++;
            Equal(0, differences);
            Console.WriteLine($"PASS {kind}, {captured.Width}×{captured.Height}, all pixels match, fixture PID {_fixture!.Id}");
        }
        finally { CloseSurface(); }
    }

    private static async Task CaptureTest()
    {
        var store = new SettingsStore(Config);
        store.Save(new Preferences { Theme = ThemeKind.Light, Welcomed = true, Notify = false });
        _app = new Controller(store, CaptureBounds);
        _app.Start(true, false);
        var original = Native.Pointer;
        try
        {
            Check(_app.Shortcut == "Ctrl+Shift+Space");
            using (var competing = new HotkeyService())
            {
                bool conflict = false;
                try { competing.Register(_app.Shortcut); }
                catch (InvalidOperationException) { conflict = true; }
                Check(conflict, "Shortcut conflict was not reported.");
            }
            Console.WriteLine("PASS global shortcut registration and collision");
            await CaptureOne("code", false, true);
            Console.WriteLine("PASS Escape discarded overlay without adding a region");
            await CaptureOne("code", false);
            if (_record) Frame(Current<DockWindow>(), 14, "The first region stays in the dock.", "1 region");
            await CaptureOne("error", true);
            var dock = Current<DockWindow>();
            Shot(dock, "captured-dock");
            if (_record)
            {
                Frame(dock, 13, "Both selections are ready.", "2 regions");
                await Press(dock, "Edit");
                await Pause(250);
                var editor = Current<EditorWindow>();
                Frame(editor, 26, "Smart Stack keeps the code and error together.", "Review");
                await Press(editor, "Dock");
                await Pause();
                Frame(dock, 15, "Finish to copy the combined image.", "Enter");
            }
            Check(dock.IsActive);
            var hwnd = new WindowInteropHelper(dock).Handle;
            Check(PostMessage(hwnd, 0x0100, 0x0D, 1));
            Check(PostMessage(hwnd, 0x0101, 0x0D, 1));
            await Until(() => _app.Session.Count == 0 && !dock.IsVisible, "Enter in dock");
            using var pasted = ImageClipboard.Paste();
            Equal(new D.Size(652, 414), pasted.Size);
            Pixel(pasted, 30, 30, D.Color.FromArgb(36, 41, 57));
            ImageFiles.Write(pasted, Path.Combine(_folder, "actual-captures.png"), ExportKind.Png, true);
            Console.WriteLine("PASS dock Enter, real clipboard and session cleanup");
            if (_record)
            {
                await RecordPaste(pasted.Size);
                return;
            }
            await CaptureOne("chat", false);
            _app.Editor();
            _app.Paste();
            await Pause();
            Equal(2, _app.Session.Count);
            Equal(pasted.Size, _app.Session.Selected!.Image.Size);
            _app.Finish();
            Equal(0, _app.Session.Count);
            Equal(4, _freezes);
            Console.WriteLine("PASS repeated session and paste into editor");
        }
        finally
        {
            CloseSurface();
            if (_safe.Contains(Native.Pointer)) SetCursorPos(original.X, original.Y);
        }
    }
}
