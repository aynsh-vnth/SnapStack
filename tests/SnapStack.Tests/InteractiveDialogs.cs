using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Automation;
using SnapStack.Core;
using SnapStack.UI;
using SnapStack.Windows;
using Forms = System.Windows.Forms;
using static SnapStack.Tests.Program;

namespace SnapStack.Tests;

internal static partial class Interactive
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint FindWindow(string className, string title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint SendMessage(nint handle, uint message, nint w, nint l);

    private static async Task AddressDialog(string title, string path)
    {
        nint handle = 0;
        try
        {
            await Until(() =>
            {
                nint found = FindWindow("#32770", title);
                if (found == 0 || GetWindowThreadProcessId(found, out uint pid) == 0 || pid != Environment.ProcessId) return false;
                handle = found;
                return true;
            }, "Waiting for owned file dialog", 15000);
            await Task.Delay(500);
            var dialog = AutomationElement.FromHandle(handle);
            var inputList = dialog.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
            AutomationElement? edit = null;
            foreach (AutomationElement control in inputList)
            {
                var parent = TreeWalker.ControlViewWalker.GetParent(control);
                if (parent.Current.AutomationId is "FileNameControlHost" or "1148")
                {
                    edit = control;
                    break;
                }
            }
            var ok = dialog.FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.AutomationIdProperty, "1"),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)));
            Check(edit != null && ok != null, "Native filename controls missing.");
            var name = (ValuePattern)edit!.GetCurrentPattern(ValuePattern.Pattern);
            edit.SetFocus();
            nint input = edit.Current.NativeWindowHandle;
            Check(input != 0 && GetWindowThreadProcessId(input, out uint owner) != 0 && owner == Environment.ProcessId);
            // UIA SetValue alone changes the visible text without always committing it
            // to IFileDialog. Type into the owned native filename edit instead.
            SendMessage(input, 0x00B1, 0, -1);
            foreach (char c in path) SendMessage(input, 0x0102, c, 1);
            await Task.Delay(150);
            Check(name.Current.Value == path, $"File dialog did not accept the test filename ({name.Current.Value.Length} of {path.Length} characters).");
            Console.WriteLine("Verified the synthetic file name in " + title);
            ((InvokePattern)ok!.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        }
        catch
        {
            if (handle != 0) PostMessage(handle, 0x10, 0, 0);
            throw;
        }
    }

    private static async Task DialogTest()
    {
        var store = new SettingsStore(Config);
        var prefs = new Preferences { Welcomed = true, Notify = false };
        store.Save(prefs);
        var targetDir = Directory.CreateDirectory(Path.Combine(_folder, "save-" + Guid.NewGuid().ToString("N"))).FullName;
        _app = new Controller(store, saveDirectory: targetDir);
        _app.Start(true, false);
        using var tray = new TrayService(_app, System.Windows.Application.Current.Dispatcher);
        _app.Demo();
        await Pause();
        var editor = Current<EditorWindow>();
        string file = Path.Combine(targetDir, "Native save test.png");
        await Task.WhenAll(Task.Run(() => AddressDialog("Save composition", file)), Press(editor, "Save as"));
        await Until(() => _app.LastExport != null, "Save As PNG completed", 25000);
        Check(string.Equals(_app.LastExport, file, StringComparison.OrdinalIgnoreCase), "Unexpected export location " + _app.LastExport);
        using (var independent = new System.Drawing.Bitmap(file))
        {
            Equal(new System.Drawing.Size(652, 414), independent.Size);
            Pixel(independent, 30, 30, System.Drawing.Color.FromArgb(36, 41, 57));
        }
        Console.WriteLine("PASS Windows Save As dialog, custom PNG path and independent decoder");
        await Task.WhenAll(Task.Run(() => AddressDialog("Add images to SnapStack", file)), Press(editor, "Import"));
        await Until(() => _app.Session.Count == 3, "Open dialog import completed", 12000);
        Equal(new System.Drawing.Size(652, 414), _app.Session.Selected!.Image.Size);
        Console.WriteLine("PASS Windows Open dialog reimport");
        string jpeg = Path.Combine(targetDir, "Custom image.jpg");
        await Task.WhenAll(Task.Run(() => AddressDialog("Save composition", jpeg)), Press(editor, "Save as"));
        await Until(() => string.Equals(_app.LastExport, jpeg, StringComparison.OrdinalIgnoreCase), "Save As JPEG completed", 25000);
        using (var independent = new System.Drawing.Bitmap(jpeg))
        {
            Equal(System.Drawing.Imaging.ImageFormat.Jpeg.Guid, independent.RawFormat.Guid);
            // The re-imported composition is 652 px wide, plus the new outer padding.
            Equal(new System.Drawing.Size(684, 840), independent.Size);
        }
        Console.WriteLine("PASS JPEG custom name and independent reopen");
        editor.Close();
        await Pause();
        Check(!editor.IsVisible && !_app.Exiting);
        Equal(3, _app.Session.Count);
        var open = tray.Menu.Items.OfType<Forms.ToolStripMenuItem>().Single(item => item.Text == "Open editor");
        open.PerformClick();
        await Until(() => editor.IsVisible, "Tray open editor");
        _app.Session.Clear();
        _app.Refresh();
        var exit = tray.Menu.Items.OfType<Forms.ToolStripMenuItem>().Single(item => item.Text == "Exit SnapStack");
        exit.PerformClick();
        await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
        {
            Check(_app.Exiting, "Tray Exit did not shut down.");
            Console.WriteLine("PASS close to tray, tray menu Open editor and Exit commands");
            _result = 0;
        });
    }
}
