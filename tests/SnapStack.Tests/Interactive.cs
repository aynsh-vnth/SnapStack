using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SnapStack.Core;
using SnapStack.UI;
using SnapStack.Windows;
using static SnapStack.Tests.Program;
using D = System.Drawing;

namespace SnapStack.Tests;

// Explicit, interactive smoke tests. No desktop access in the default suite.
internal static partial class Interactive
{

    private static string _folder = "";
    private static Controller _app = null!;
    private static int _result = 1;
    private static readonly string Config = Path.Combine(Path.GetTempPath(), "SnapStackUI-" + Guid.NewGuid().ToString("N"));

    internal static int Run(string[] args)
    {
        if (args is ["--test-surface", var kind, var owner])
            return Surface(kind, int.Parse(owner));
        if (args.Length != 2 || args[0] is not ("--ui-test" or "--drag-test" or "--capture-test-replace" or "--dialog-test" or "--record-demo-replace" or "--paste-test-replace" or "--verify-restart"))
        {
            Console.Error.WriteLine("See docs/TESTING.md for optional test modes.");
            return 2;
        }
        _folder = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(_folder);
        _record = args[0] == "--record-demo-replace";
        var host = new Application();
        host.Resources = new ResourceDictionary { Source = new Uri("pack://application:,,,/SnapStack;component/Theme.xaml") };
        host.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        host.DispatcherUnhandledException += (_, e) =>
        {
            Console.Error.WriteLine(e.Exception);
            e.Handled = true;
            _app?.Dispose();
            host.Shutdown(1);
        };
        host.Dispatcher.InvokeAsync(async () =>
        {
            try
            {
                if (args[0] == "--ui-test") await EditorTest();
                else if (args[0] == "--drag-test") await DragTest();
                else if (args[0] == "--verify-restart") await RestartTest();
                else if (args[0] == "--dialog-test") await DialogTest();
                else if (args[0] == "--paste-test-replace")
                {
                    _app = new Controller(new SettingsStore(Config));
                    _app.Demo();
                    await Pause();
                    _app.Finish();
                    await RecordPaste(new D.Size(652, 414));
                }
                else await CaptureTest();
                _result = 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); }
            finally
            {
                _app?.Dispose();
                host.Shutdown(_result);
            }
        });
        try { return host.Run(); }
        finally { if (Directory.Exists(Config)) Directory.Delete(Config, true); }
    }

    private static async Task EditorTest()
    {
        var store = new SettingsStore(Config);
        store.Save(new Preferences { Theme = ThemeKind.Light, Notify = false });
        _app = new Controller(store);
        _app.Start(false, false);
        await Pause();
        var welcome = Current<WelcomeWindow>();
        Shot(welcome, "welcome");
        await Press(welcome, "Try a local demo");
        var editor = Current<EditorWindow>();
        Equal(2, _app.Session.Count);
        Check(_app.Preferences.Welcomed);
        Check(editor.IsVisible);
        Shot(editor, "editor");
        Console.WriteLine("PASS welcome and local demo");
        foreach (var kind in Enum.GetValues<Core.LayoutKind>())
        {
            if (_app.Style.Layout != kind) await Press(editor, Ui.Layouts[(int)kind]);
            Equal(kind, _app.Style.Layout);
            var preview = Find<Image>(editor, "Combined image preview");
            Check(preview.Source != null, "Missing preview for " + kind);
        }
        Find<TextBox>(editor, "First label").Text = "Code";
        Find<TextBox>(editor, "Second label").Text = "Console";
        await Press(editor, "Swap positions");
        Equal("Console", _app.Style.FirstLabel);
        Equal(136, _app.Session.Frames[0].Image.Height);
        await Press(editor, "Undo · Ctrl+Z");
        Equal(234, _app.Session.Frames[0].Image.Height);
        Equal("Code", _app.Style.FirstLabel);
        await Press(editor, "Vertical");
        await Press(editor, "Remove · Delete");
        Equal(1, _app.Session.Count);
        await Press(editor, "Undo · Ctrl+Z");
        Equal(2, _app.Session.Count);
        Console.WriteLine("PASS six layout controls, compare labels, swap, remove and undo");
        using (var sample = Samples.Conversation())
        {
            string location = Path.Combine(_folder, "conversation.png");
            ImageFiles.Write(sample, location, ExportKind.Png, true);
            _app.ImportPaths([location]);
        }
        Equal(3, _app.Session.Count);
        await Press(editor, "Gap Cut");
        Find<TextBox>(editor, "Cut start").Text = "76";
        Find<TextBox>(editor, "Cut end").Text = "228";
        await Pause();
        Check(editor.HasDraft && !Find<Button>(editor, "Copy image").IsEnabled, "Draft guard");
        Shot(editor, "gap-cut-editor");
        await Press(editor, "Apply");
        Equal(161, _app.Session.Selected!.Image.Height);
        await Press(editor, "Back to layout");
        await Press(editor, "Redact");
        Find<TextBox>(editor, "Left edge").Text = "5";
        Find<TextBox>(editor, "Right edge").Text = "85";
        Find<TextBox>(editor, "Cut start").Text = "6";
        Find<TextBox>(editor, "Cut end").Text = "36";
        await Pause();
        await Press(editor, "Back to layout");
        Check(editor.HasDraft, "Leaving the tool must not silently lose a draft redaction.");
        await Press(editor, "Apply");
        Pixel(_app.Session.Selected!.Image, 20, 15, D.Color.Black);
        await Press(editor, "Reset region");
        Equal(304, _app.Session.Selected.Image.Height);
        await Press(editor, "Undo · Ctrl+Z");
        Equal(161, _app.Session.Selected.Image.Height);
        await Press(editor, "Back to layout");
        Console.WriteLine("PASS import, live Gap Cut, solid cover, apply, undo, reset");
        await Press(editor, "Annotate · Outline, arrow or text label");
        foreach (var tool in new[] { Tool.Outline, Tool.Arrow, Tool.Label })
        {
            Find<ComboBox>(editor, "Edit tool").SelectedIndex = (int)tool;
            if (tool == Tool.Label) Find<TextBox>(editor, "Label text").Text = "Review";
            Find<TextBox>(editor, "Left edge").Text = "95";
            Find<TextBox>(editor, "Right edge").Text = "400";
            Find<TextBox>(editor, "Cut start").Text = "20";
            Find<TextBox>(editor, "Cut end").Text = "65";
            await Pause();
            await Press(editor, "Apply");
            Equal(tool, _app.Session.Selected!.Edits[^1].Tool);
            await Press(editor, "Undo · Ctrl+Z");
        }
        await Press(editor, "Back to layout");
        Console.WriteLine("PASS annotation tools and undo");
        await Press(editor, "Dock");
        var dock = Current<DockWindow>();
        Shot(dock, "dock");
        await Press(dock, "Move earlier · Ctrl+Up");
        Equal(1, _app.Session.SelectedIndex);
        await Press(dock, "Move later · Ctrl+Down");
        Equal(2, _app.Session.SelectedIndex);
        await Press(dock, "Edit");
        await Press(editor, "Settings");
        var settings = Current<SettingsWindow>();
        Shot(settings, "settings");
        Find<ComboBox>(settings, "Theme").SelectedIndex = 2;
        Find<TextBox>(settings, "Outer padding").Text = "24";
        Find<TextBox>(settings, "Capture shortcut").Text = "Ctrl+Shift+Alt+F7";
        await Press(settings, "Save settings");
        Check(Ui.Dark && !settings.IsVisible);
        var reloaded = new SettingsStore(Config).Load();
        Equal(ThemeKind.Dark, reloaded.Theme);
        Equal(24, reloaded.Style.Padding);
        Equal("Ctrl+Alt+Shift+F7", reloaded.Shortcut);
        using (var originalBinding = new HotkeyService()) originalBinding.Register("Ctrl+Shift+Space");
        await Press(editor, "Smart Stack");
        await Pause();
        Shot(editor, "editor-dark");
        await Press(editor, "Help · F1");
        var help = Current<InfoWindow>();
        await Press(help, "Close");
        Check(!help.IsVisible);
        Console.WriteLine("PASS dock, movement, settings persistence, dark theme and help");
        _app.Dispose();
        editor.Close();
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, CreateNoWindow = true };
        start.ArgumentList.Add("--verify-restart");
        start.ArgumentList.Add(Config);
        using var child = Process.Start(start)!;
        await child.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30));
        Equal(0, child.ExitCode);
        Console.WriteLine("PASS clean process restart with saved shortcut, theme, padding and no session images");
    }

    private static async Task RestartTest()
    {
        var store = new SettingsStore(_folder);
        var prefs = store.Load();
        Check(prefs.Welcomed && prefs.Shortcut == "Ctrl+Alt+Shift+F7" && prefs.Theme == ThemeKind.Dark);
        _app = new Controller(store);
        _app.Start(false, false);
        await Pause();
        var editor = Current<EditorWindow>();
        Check(Ui.Dark && editor.IsVisible && _app.Shortcut == prefs.Shortcut);
        Equal(0, _app.Session.Count);
        Equal("24", Find<TextBox>(editor, "Outer padding").Text);
    }

    private static async Task Pause(int ms = 155)
    {
        await Task.Delay(ms);
        await Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
    }

    private static async Task Until(Func<bool> condition, string task, int timeout = 7500)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            if (watch.ElapsedMilliseconds > timeout) throw new TimeoutException(task);
            await Task.Delay(45);
        }
    }

    private static T Current<T>() where T : Window =>
        Application.Current.Windows.OfType<T>().FirstOrDefault(x => x.IsVisible) ??
        throw new InvalidOperationException("No visible " + typeof(T).Name);

    private static T Find<T>(DependencyObject root, string label) where T : FrameworkElement
    {
        T? Match(DependencyObject node)
        {
            if (node is T element && element.IsVisible && AutomationProperties.GetName(element) == label) return element;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
                if (Match(VisualTreeHelper.GetChild(node, i)) is { } found) return found;
            return null;
        }
        return Match(root) ?? throw new InvalidOperationException($"Missing {typeof(T).Name} {label}");
    }

    private static async Task Press(Window window, string name)
    {
        var button = Find<Button>(window, name);
        Check(button.IsEnabled, "Disabled " + name);
        ((IInvokeProvider)new ButtonAutomationPeer(button)).Invoke();
        await Pause();
    }

    private static RenderTargetBitmap Client(Window window)
    {
        window.UpdateLayout();
        var panel = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
        var output = new RenderTargetBitmap((int)Math.Ceiling(panel.ActualWidth), (int)Math.Ceiling(panel.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        output.Render(panel);
        return output;
    }

    private static void Shot(Window window, string name) => WriteFrame(Client(window), name);

    private static void WriteFrame(BitmapSource output, string name)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(output));
        using var stream = File.Create(Path.Combine(_folder, name + ".png"));
        encoder.Save(stream);
    }
}
