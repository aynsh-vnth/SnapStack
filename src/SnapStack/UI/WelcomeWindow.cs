using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using static SnapStack.UI.Ui;

namespace SnapStack.UI;

internal sealed class WelcomeWindow : Window
{
    private readonly TextBlock _key;
    internal WelcomeWindow(Controller app)
    {
        Ui.WindowStyle(this, "Welcome to SnapStack", 662, 489);
        ResizeMode = ResizeMode.CanMinimize;
        var header = Split(Brand(32), Row(IconButton(Ui.Help, "Help", app.Help),
            IconButton(Ui.Settings, "Settings", app.Settings), IconButton(Ui.Exit, "Exit SnapStack", app.Quit)));
        _key = Text(app.Shortcut, 12, "AccentText", true);
        var intro = Column(Text("Capture anywhere. Combine instantly.", 25, "Text", true),
            Body("Collect just the parts you need from different windows and paste one clean image.", 14).Margin(0, 6));
        StackPanel Step(string index, string title, string body)
        {
            var badge = Box(Text(index, 12, "AccentText", true), "Tint", 0, 15);
            badge.Width = badge.Height = 30;
            badge.HorizontalAlignment = HorizontalAlignment.Left;
            badge.Child.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            return Column(badge, Text(title, 14, "Text", true).Margin(0, 10), Body(body, 12.5).Margin(0, 5)).Margin(9, 3, 9, 6);
        }
        var steps = Box(GridCols("* * *",
            Step("1", "Capture an area", "Use the shortcut, then drag over what you need."),
            Step("2", "Add another area", "Switch windows and use the same shortcut again."),
            Step("3", "Combine and paste", "Press Enter in the dock, then paste with Ctrl+V.")), "Surface", 12, 12, true);
        var start = Ui.Button("Start capture", app.Capture, Ui.Camera, true);
        start.MinHeight = 40;
        var editor = Ui.Button("Open editor", app.Editor, Ui.Edit);
        editor.MinHeight = 40;
        var sample = Link("Try a local demo", app.Demo, "\uE768");
        var footer = Split(Row(Text("Capture shortcut", 12, "Muted").Margin(0, 0, 10), Box(_key, "Tint", 7, 6)),
            Link("About", app.About));
        var body = Column(header, intro.Margin(0, 24), steps.Margin(0, 22), Row(start, editor.Margin(10), sample.Margin(10)).Margin(0, 20),
            footer.Margin(0, 16)).Margin(28, 21, 28, 20);
        Content = Scroll(body);
        Activated += (_, _) => _key.Text = app.Shortcut;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { app.CloseView(this); e.Handled = true; }
            if (e.Key == Key.F1) { app.Help(); e.Handled = true; }
        };
        Closing += (_, e) =>
        {
            if (app.Exiting) return;
            e.Cancel = true;
            app.CloseView(this);
        };
    }
}

internal sealed class InfoWindow : Window
{
    internal InfoWindow(bool about)
    {
        Ui.WindowStyle(this, about ? "About SnapStack" : "SnapStack help", 512, about ? 355 : 558);
        ShowInTaskbar = false;
        var body = Column(Brand(34).Margin(0, 0, 0, 18));
        void Add(string title, string message)
        {
            body.Children.Add(Text(title, 14, "Text", true).Margin(0, 0, 0, 5));
            body.Children.Add(Body(message, 13).Margin(0, 0, 0, 15));
        }
        if (about)
        {
            Add("SnapStack 1.0.0", "Capture anywhere. Combine instantly. An offline screenshot utility for Windows 11.");
            Add("Open source · MIT licence", "© 2026 SnapStack Contributors. All captures stay in memory until you copy, save or discard them. No tracking or uploads.");
        }
        else
        {
            Add("Capture across windows", "Use the capture shortcut from Settings, drag to select, switch apps and repeat. Escape cancels the overlay. Use arrows to position the crosshair, Space to anchor and Enter to select. Hold Shift for 10 px steps.");
            Add("Review and finish", "Drag thumbnails or press Ctrl+Up / Ctrl+Down to reorder. Delete removes a region. Ctrl+Z undoes an action. Press Enter in the dock to finish. Escape hides the dock without discarding.");
            Add("Edit and export", "In the editor, Ctrl+O imports files and Ctrl+V adds an image. Ctrl+C copies the result and Ctrl+S saves it. Compare is available with exactly two regions. Copy keeps the session open. Finish clears it.");
            Add("Gap Cut and solid cover", "Choose a region, drag a strip or rectangle, review it and click Apply. The separator marks omitted content. Use a solid cover for private details. Verify your result before sharing.");
            Add("Tray and privacy", "Double-click the tray icon to reopen. Discard clears the in-memory session. Clipboard copies and saved files may outlive the session. The tray menu includes Exit.");
        }
        var close = Ui.Button("Close", Close, primary: true);
        close.IsCancel = true;
        close.HorizontalAlignment = HorizontalAlignment.Right;
        Content = GridRows("* auto", Scroll(body), close.Margin(0, 12)).Margin(22, 22, 22, 18);
    }
}
