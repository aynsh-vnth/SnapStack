using System;
using System.Collections.Specialized;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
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
    [DllImport("user32.dll")]
    private static extern void mouse_event(uint flags, uint dx, uint dy, uint data, nuint extraInfo);

    private static D.Point CenterPoint(FrameworkElement control)
    {
        var point = control.PointToScreen(new Point(control.ActualWidth / 2, control.ActualHeight / 2));
        return new D.Point((int)point.X, (int)point.Y);
    }

    // Only start a gesture when the named test windows own both hit targets.
    private static async Task MouseDrag(Window source, Window destination, D.Point from, D.Point to)
    {
        nint first = new WindowInteropHelper(source).Handle, last = new WindowInteropHelper(destination).Handle;
        Ui.BringForward(source);
        await Pause();
        if (GetForegroundWindow() != first)
        {
            await Task.Run(() => AutomationElement.FromHandle(first).SetFocus());
            await Pause();
        }
        await Task.Run(async () =>
        {
            Check(GetAsyncKeyState(1) >= 0 && GetAsyncKeyState(2) >= 0, "Release the mouse buttons before this test.");
            Check(WindowFromPoint(from) == first && WindowFromPoint(to) == last, "Test target is obscured.");
            Check(SetCursorPos(from.X, from.Y));
            await Task.Delay(120);
            Check(GetForegroundWindow() == first && Native.Pointer == from && WindowFromPoint(from) == first,
                "The test does not have focus.");
            mouse_event(2, 0, 0, 0, 0);
            try
            {
                await Task.Delay(120);
                for (int i = 1; i <= 20; i++)
                {
                    var next = new D.Point(from.X + (to.X - from.X) * i / 20, from.Y + (to.Y - from.Y) * i / 20);
                    nint target = WindowFromPoint(next);
                    Check(target == first || target == last, "An unrelated window interrupted the drag.");
                    Check(SetCursorPos(next.X, next.Y));
                    await Task.Delay(38);
                }
                await Task.Delay(170);
                Check(WindowFromPoint(Native.Pointer) == last);
            }
            finally { mouse_event(4, 0, 0, 0, 0); }
        });
        await Pause(300);
    }

    private static async Task DragTest()
    {
        var store = new SettingsStore(Config);
        store.Save(new Preferences { Welcomed = true, Notify = false });
        _app = new Controller(store);
        _app.Demo();
        await Pause(300);
        var editor = Current<EditorWindow>();
        var list = Find<ListBox>(editor, "Captured regions");
        var first = (ListBoxItem)list.Items[0];
        var second = (ListBoxItem)list.Items[1];
        D.Point before = Native.Pointer;
        nint editorHandle = new WindowInteropHelper(editor).Handle;
        try
        {
            await MouseDrag(editor, editor, CenterPoint(first), CenterPoint(second));
            Equal(136, _app.Session.Frames[0].Image.Height);
            Equal(234, _app.Session.Frames[1].Image.Height);
            Console.WriteLine("PASS real pointer drag reordered thumbnails");
            Check(GetForegroundWindow() == editorHandle);
            Check(PostMessage(editorHandle, 0x100, 0x2E, 1));
            Check(PostMessage(editorHandle, 0x101, 0x2E, 1));
            await Pause(220);
            Equal(1, _app.Session.Count);
            Check(GetForegroundWindow() == editorHandle);
            keybd_event(0x11, 0, 0, 0);
            keybd_event(0x5A, 0, 0, 0);
            keybd_event(0x5A, 0, 2, 0);
            keybd_event(0x11, 0, 2, 0);
            await Pause(220);
            Equal(2, _app.Session.Count);
            Console.WriteLine("PASS keyboard Delete and Ctrl+Z");
            string file = Path.Combine(Config, "fixture.png");
            using (var sample = Samples.Card(true)) ImageFiles.Write(sample, file, ExportKind.Png, false);
            var dragSource = new Border { Background = Brushes.Navy, Child = new TextBlock
            {
                Text = "Synthetic PNG", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            }};
            var fixture = new Window
            {
                Owner = editor, Title = "Drag source", Width = 150, Height = 66, WindowStyle = WindowStyle.None,
                ResizeMode = ResizeMode.NoResize, Left = editor.Left + 35, Top = editor.Top + 320,
                WindowStartupLocation = WindowStartupLocation.Manual, Content = dragSource, Topmost = true
            };
            bool started = false;
            dragSource.MouseMove += (_, e) =>
            {
                if (started || e.LeftButton != MouseButtonState.Pressed) return;
                started = true;
                var data = new DataObject();
                data.SetFileDropList(new StringCollection { file });
                DragDrop.DoDragDrop(dragSource, data, DragDropEffects.Copy);
            };
            fixture.Show();
            await Pause();
            var preview = Find<Image>(editor, "Combined image preview");
            await MouseDrag(fixture, editor, CenterPoint(dragSource), CenterPoint(preview));
            fixture.Close();
            Check(started);
            Equal(3, _app.Session.Count);
            Equal(new D.Size(346, 180), _app.Session.Selected!.Image.Size);
            Console.WriteLine("PASS native drag and drop imported a synthetic PNG file");
        }
        finally
        {
            if (WindowFromPoint(Native.Pointer) == editorHandle) SetCursorPos(before.X, before.Y);
        }
    }
}
