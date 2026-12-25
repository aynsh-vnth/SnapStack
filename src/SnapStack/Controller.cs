using Microsoft.Win32;
using System.Diagnostics;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using SnapStack.UI;
using SnapStack.Windows;

namespace SnapStack;

internal sealed class Controller : IDisposable
{
    private readonly SettingsStore _store;
    private readonly HotkeyService _hotkey;
    private readonly Func<Rectangle> _desktop;
    private string? _saveDirectory;
    private TrayService? _tray;
    private EditorWindow? _editor;
    private DockWindow? _dock;
    private WelcomeWindow? _welcome;
    private Window? _dialog;
    private SelectionOverlay? _overlay;
    private Notice? _notice;
    private bool _capturing;
    private bool _modal;
    private bool _exiting;
    private bool _disposed;
    private bool _registered;
    private string _status = "Ready";
    internal Preferences Preferences { get; private set; }
    internal CaptureSession Session { get; } = new();
    internal StyleOptions Style { get; private set; }
    internal string Status => _status;
    internal string Shortcut => _registered ? Preferences.Shortcut : "Shortcut unavailable";
    internal string? LastExport { get; private set; }
    internal bool Exiting => _exiting;
    internal bool Capturing => _capturing;
    internal string FinishText => Preferences.CopyOnFinish ? "Finish & copy" : "Finish & save";

    internal Controller(SettingsStore store, Func<Rectangle>? desktop = null, string? saveDirectory = null)
    {
        _store = store;
        Preferences = store.Load();
        Style = Preferences.Style;
        _desktop = desktop ?? (() => Native.Desktop);
        _saveDirectory = saveDirectory;
        Ui.SetTheme(Preferences.Theme);
        _hotkey = new();
        _hotkey.Pressed += Capture;
    }

    internal void Start(bool trayOnly, bool useTray = true)
    {
        if (useTray) _tray = new(this, Application.Current.Dispatcher);
        try { _hotkey.Register(Preferences.Shortcut); _registered = true; }
        catch (InvalidOperationException error)
        {
            _tray?.SetHotkey("");
            _status = error.Message;
        }
        if (!trayOnly || !_registered || _store.Recovered) Activate();
        if (!_registered) Error(_status);
        else if (_store.Recovered) Error("Your preferences couldn't be read. SnapStack loaded the defaults. Use Settings to save a new copy.");
    }

    internal void Activate()
    {
        if (_modal || _capturing || _exiting) return;
        if (!Preferences.Welcomed && Session.Count == 0) Welcome();
        else if (Session.Count > 0 && _dock?.IsVisible == true) Dock();
        else Editor();
    }

    private void Welcome()
    {
        _welcome ??= new WelcomeWindow(this);
        _editor?.Hide();
        _dock?.Hide();
        Ui.BringForward(_welcome);
    }

    internal void Acknowledge()
    {
        if (Preferences.Welcomed) return;
        Preferences = Preferences with { Welcomed = true };
        try { _store.Save(Preferences); }
        catch (Exception ex) { Error("Your preferences couldn't be saved. " + ex.Message); }
    }

    internal void Editor()
    {
        if (_modal || _capturing || _exiting) return;
        Acknowledge();
        _welcome?.Hide();
        _dock?.Hide();
        _editor ??= new EditorWindow(this);
        _editor.RefreshView();
        Ui.BringForward(_editor);
    }

    internal void Dock()
    {
        if (_modal || _capturing || _exiting || PendingEdit()) return;
        Acknowledge();
        _welcome?.Hide();
        _editor?.Hide();
        _dock ??= new DockWindow(this);
        _dock.RefreshView();
        Ui.BringForward(_dock);
        _dock.FocusSelected();
    }

    internal void CloseView(Window window)
    {
        if (_exiting) return;
        if (window == _editor && PendingEdit()) return;
        if (window == _welcome) Acknowledge();
        if (!Preferences.CloseToTray) { Quit(); return; }
        window.Hide();
        if (window == _editor) _editor?.ReleasePreview();
        if (Preferences.Notify) Notify(Session.Count == 0 ? "SnapStack is in the system tray" : "Session kept in memory");
    }

    private Window? Visible => new Window?[] { _dialog, _editor, _dock, _welcome }
        .FirstOrDefault(w => w?.IsVisible == true);

    private bool PendingEdit()
    {
        if (_editor?.HasDraft != true) return false;
        _editor.ShowPendingNotice();
        Ui.BringForward(_editor);
        return true;
    }

    private void ShowDialog(Window window)
    {
        if (_modal || _capturing || _exiting) return;
        if (Visible is { } owner)
        {
            window.Owner = owner;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        _modal = true;
        _dialog = window;
        try { window.ShowDialog(); }
        finally { _dialog = null; _modal = false; Refresh(); }
    }

    internal void Settings()
    {
        if (_modal || _capturing) return;
        try { ShowDialog(new SettingsWindow(this)); }
        catch (Exception e) { Error(e.Message); }
    }

    internal void SaveSettings(Preferences next, bool startup)
    {
        var previous = Preferences;
        bool previousStart = Native.StartsWithWindows();
        bool wasRegistered = _registered;
        _hotkey.Register(next.Shortcut);
        try
        {
            if (startup != previousStart) Native.SetStartup(startup);
            _store.Save(next);
        }
        catch
        {
            if (wasRegistered) _hotkey.Register(previous.Shortcut);
            else _hotkey.Unregister();
            if (startup != previousStart) Native.SetStartup(previousStart);
            throw;
        }
        _registered = true;
        Preferences = next;
        _tray?.SetHotkey(next.Shortcut);
        Ui.SetTheme(next.Theme);
        if (Session.Count == 0 || Style == previous.Style) Style = next.Style;
        _status = "Settings saved";
    }

    internal void Help() => ShowDialog(new InfoWindow(false));
    internal void About() => ShowDialog(new InfoWindow(true));

    internal async void Capture()
    {
        if (_capturing || _modal || _exiting || PendingEdit()) return;
        if (Session.Count >= Limits.MaxItems)
        {
            Error("You have 24 regions. Remove or finish before capturing another.");
            return;
        }
        _capturing = true;
        var previous = Visible;
        _notice?.Close();
        previous?.Hide();
        Bitmap? crop = null;
        string? failure = null;
        bool finish = false;
        try
        {
            // Let the compositor remove our windows before taking one desktop snapshot.
            await Task.Delay(85);
            if (_exiting) return;
            Native.DwmFlush();
            var bounds = _desktop();
            using var screen = ScreenCapture.Freeze(bounds);
            var message = Session.Count == 0 ? "Drag to select   ·   Esc to cancel" :
                $"Drag to add region {Session.Count + 1}   ·   Enter to finish   ·   Esc to cancel";
            _overlay = new SelectionOverlay(bounds, ImageFiles.Source(screen), message);
            _overlay.ShowDialog();
            if (!_overlay.Result.IsEmpty) crop = ScreenCapture.Crop(screen, _overlay.Result);
            finish = _overlay.FinishRequested;
        }
        catch (Exception ex) { failure = Friendly(ex); }
        finally
        {
            _overlay = null;
            _capturing = false;
        }
        if (_exiting) { crop?.Dispose(); return; }
        if (crop != null)
        {
            Acknowledge();
            try
            {
                Add(crop);
                Dock();
                return;
            }
            catch (Exception e) { failure = Friendly(e); }
        }
        if (previous != null) Ui.BringForward(previous);
        else if (Session.Count > 0) Dock();
        if (failure != null) Error(failure);
        else if (finish && Session.Count > 0) Finish();
    }

    private void Add(Bitmap image)
    {
        try { Session.Add(image); }
        catch { image.Dispose(); throw; }
        NormalizeLayout();
        _status = $"Added {image.Width} × {image.Height} px";
        _editor?.CancelDraft();
    }

    private void NormalizeLayout()
    {
        if (Style.Layout == LayoutKind.Compare && Session.Count != 2)
            Style = Style with { Layout = LayoutKind.SmartStack };
    }

    internal void ChangeStyle(StyleOptions value)
    {
        if (value.Layout == LayoutKind.Compare && Session.Count != 2)
        {
            _status = "Compare needs exactly two regions";
            Refresh();
            return;
        }
        Style = value.Validated();
        _status = "Preview updated";
        Refresh(false);
    }

    internal void Select(int index)
    {
        if (index == Session.SelectedIndex || PendingEdit()) return;
        Session.Select(index);
        _editor?.CancelDraft();
        Refresh(false);
    }

    internal void Move(int from, int to)
    {
        if (PendingEdit() || from == to || (uint)from >= (uint)Session.Count || (uint)to >= (uint)Session.Count) return;
        Change(() => Session.Move(from, to), "Order updated");
    }
    internal void MoveSelected(int step) => Move(Session.SelectedIndex, Session.SelectedIndex + step);
    internal void Remove()
    {
        if (!PendingEdit() && Session.Selected != null)
            Change(() => Session.Remove(Session.SelectedIndex), "Region removed · Ctrl+Z to undo");
    }
    internal void Undo()
    {
        if (_editor?.HasDraft == true) { _editor.CancelDraft(); return; }
        if (Session.UndoLabel is { } label) Change(() => Session.Undo(), $"Undid {label}");
    }

    internal void ResetEdits() => Change(Session.Reset, "Original restored");
    internal void Apply(Edit edit) => Change(() => Session.Apply(edit),
        edit.IsCut ? "Gap Cut applied" : edit.Tool == Tool.Redact ? "Solid cover applied" : "Annotation applied");

    private void Change(Action action, string status)
    {
        try
        {
            var first = Style.Layout == LayoutKind.Compare && Session.Count == 2 ? Session.Frames[0] : null;
            action();
            if (first != null && Session.Count == 2 && Session.Frames[1] == first)
                Style = Style with { FirstLabel = Style.SecondLabel, SecondLabel = Style.FirstLabel };
            _status = status;
            NormalizeLayout();
            _editor?.CancelDraft();
            Refresh();
        }
        catch (Exception ex) { Error(Friendly(ex)); }
    }

    internal void Refresh(bool list = true)
    {
        if (_dock?.IsVisible == true) _dock.RefreshView(list);
        if (_editor?.IsVisible == true) _editor.RefreshView(list);
    }

    internal void Demo()
    {
        if (Session.Count > 0) return;
        try
        {
            Add(Samples.Code());
            Add(Samples.Error());
            Style = Style with { Layout = LayoutKind.Vertical };
            _status = "Local samples · Drag to reorder, edit a region or copy the result";
            Editor();
        }
        catch (Exception ex) { Error(Friendly(ex)); }
    }

    internal void Import()
    {
        if (_modal || _capturing || PendingEdit()) return;
        var picker = new OpenFileDialog
        {
            Title = "Add images to SnapStack", Multiselect = true,
            Filter = "Image files|*.png;*.jpg;*.jpeg;*.bmp"
        };
        bool opened;
        _modal = true;
        try { opened = picker.ShowDialog(Visible) == true; }
        finally { _modal = false; }
        if (opened) ImportPaths(picker.FileNames);
    }

    internal void ImportPaths(IEnumerable<string> paths)
    {
        if (PendingEdit()) return;
        string? error = null;
        int before = Session.Count;
        foreach (string path in paths)
        {
            try
            {
                if (Session.Count >= Limits.MaxItems) throw new InvalidOperationException("Each session holds up to 24 regions.");
                Add(ImageFiles.Read(path));
            }
            catch (Exception ex) { error = $"Couldn't add {Path.GetFileName(path)}. {Friendly(ex)}"; break; }
        }
        if (Session.Count > before) Editor();
        if (error != null) Error(error);
    }

    internal void Paste()
    {
        if (PendingEdit()) return;
        try { Add(ImageClipboard.Paste()); Editor(); }
        catch (Exception ex) { Error(Friendly(ex)); }
    }

    private Bitmap Compose()
    {
        if (_editor?.HasDraft == true)
            throw new InvalidOperationException("Apply or cancel the pending edit before exporting.");
        return CompositionEngine.Render(Session.Frames.Select(f => f.Image).ToArray(), Style);
    }

    private bool CopyResult()
    {
        try
        {
            using var output = Compose();
            ImageClipboard.Copy(_hotkey.Handle, output);
            _status = $"Copied {output.Width} × {output.Height} px · Paste with Ctrl+V";
            return true;
        }
        catch (Exception e) { Error(Friendly(e)); return false; }
    }

    internal void Copy()
    {
        if (Session.Count == 0 || !CopyResult()) return;
        Refresh(false);
        Notify("Copied · Paste with Ctrl+V");
    }

    internal void Save()
    {
        if (Session.Count == 0 || !SaveResult()) return;
        Refresh(false);
        Notify("Image saved");
    }

    private bool SaveResult()
    {
        if (_modal || _capturing || PendingEdit()) return false;
        _modal = true;
        try
        {
            var dialog = new SaveFileDialog
            {
                Title = "Save composition",
                FileName = Path.GetFileNameWithoutExtension(ImageFiles.FileName(DateTime.Now, Preferences.Format)),
                Filter = "PNG image|*.png|JPEG image|*.jpg;*.jpeg", AddExtension = true,
                FilterIndex = Preferences.Format == ExportKind.Png ? 1 : 2, OverwritePrompt = false,
                CheckPathExists = true, RestoreDirectory = true, AddToRecent = false
            };
            if (_saveDirectory != null && Directory.Exists(_saveDirectory)) dialog.InitialDirectory = _saveDirectory;
            if (dialog.ShowDialog(Visible) != true) return false;
            string path = dialog.FileName;
            var format = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".png" => ExportKind.Png,
                ".jpg" or ".jpeg" => ExportKind.Jpeg,
                _ => throw new InvalidOperationException("Use a .png, .jpg or .jpeg filename.")
            };
            bool overwrite = File.Exists(path);
            if (overwrite && !Confirm($"Replace “{Path.GetFileName(path)}”? The previous file will be lost.")) return false;
            using var image = Compose();
            ImageFiles.Write(image, path, format, overwrite);
            LastExport = path;
            _saveDirectory = Path.GetDirectoryName(path);
            _status = "Saved " + Path.GetFileName(path);
            return true;
        }
        catch (Exception ex) { Error(Friendly(ex)); return false; }
        finally { _modal = false; }
    }

    internal void Reveal()
    {
        if (LastExport == null) return;
        try
        {
            if (!File.Exists(LastExport)) throw new FileNotFoundException("The exported file was moved or removed.");
            Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + LastExport + "\"") { UseShellExecute = true });
        }
        catch (Exception e) { Error(Friendly(e)); }
    }

    internal void Finish()
    {
        if (_modal || _capturing || Session.Count == 0) return;
        bool copy = Preferences.CopyOnFinish;
        if (!(copy ? CopyResult() : SaveResult())) return;
        Clear();
        _dock?.Hide();
        _editor?.Hide();
        Notify(copy ? "Copied · Paste with Ctrl+V" : "Image saved");
    }

    private void Clear()
    {
        _editor?.ClearSession();
        _dock?.ClearSession();
        Session.Clear();
        Style = Preferences.Style;
        _status = "Ready";
    }

    internal void Discard()
    {
        if (Session.Count > 0 && !Confirm("Discard every region and edit in this session?")) return;
        Clear();
        _dock?.Hide();
        Refresh();
    }

    internal void Keys(KeyEventArgs e, bool editor)
    {
        if (e.Handled || Keyboard.FocusedElement is TextBoxBase) return;
        if (Keyboard.FocusedElement is ComboBox { IsDropDownOpen: true }) return;
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.Z: Undo(); break;
                case Key.V when editor: Paste(); break;
                case Key.O: Import(); break;
                case Key.C: Copy(); break;
                case Key.S: Save(); break;
                case Key.Up: MoveSelected(-1); break;
                case Key.Down: MoveSelected(1); break;
                default: return;
            }
        }
        else if (Keyboard.Modifiers == ModifierKeys.None)
        {
            switch (e.Key)
            {
                case Key.Enter when Keyboard.FocusedElement is not ButtonBase: Finish(); break;
                case Key.Delete: Remove(); break;
                case Key.Escape when !editor: _dock?.Hide(); break;
                case Key.F1: Help(); break;
                default: return;
            }
        }
        else return;
        e.Handled = true;
    }

    private void Notify(string text)
    {
        if (!Preferences.Notify) return;
        _notice?.Close();
        _notice = new Notice(text);
        _notice.Closed += (_, _) => _notice = null;
        _notice.Show();
    }

    private bool Confirm(string prompt)
    {
        bool old = _modal;
        _modal = true;
        try
        {
            return (Visible is { } owner
                ? MessageBox.Show(owner, prompt, "SnapStack", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)
                : MessageBox.Show(prompt, "SnapStack", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No)) == MessageBoxResult.Yes;
        }
        finally { _modal = old; }
    }

    private static string Friendly(Exception ex) => ex switch
    {
        OutOfMemoryException => "Windows couldn't reserve enough memory. Try a smaller image or a lower output scale.",
        FileFormatException or NotSupportedException => "Use a valid PNG, JPEG or BMP image.",
        _ => ex.Message
    };

    internal void Error(string message)
    {
        bool old = _modal;
        _modal = true;
        try
        {
            if (Visible is { } owner)
                MessageBox.Show(owner, message, "SnapStack", MessageBoxButton.OK, MessageBoxImage.Information);
            else MessageBox.Show(message, "SnapStack", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        finally { _modal = old; }
    }

    internal void Quit()
    {
        if (_modal || _exiting) return;
        if (Session.Count > 0 && !Confirm("Exit SnapStack and discard the current session?")) return;
        _exiting = true;
        _overlay?.Cancel();
        Application.Current.Dispatcher.InvokeAsync(() => Application.Current.Shutdown());
    }

    public void Dispose()
    {
        if (_disposed) return;
        _exiting = true;
        _disposed = true;
        _tray?.Dispose();
        _hotkey.Dispose();
        Session.Dispose();
    }
}
