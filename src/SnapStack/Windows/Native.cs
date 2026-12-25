using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;
using Microsoft.Win32;

namespace SnapStack.Windows;

internal static class Native
{
    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    internal static extern bool UnregisterHotKey(nint hwnd, int id);

    [DllImport("user32.dll")]
    internal static extern bool SetForegroundWindow(nint hwnd);

    [DllImport("user32.dll")]
    internal static extern bool GetCursorPos(out Point position);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    internal static extern int GetSystemMetrics(int index);

    [DllImport("dwmapi.dll")]
    internal static extern int DwmFlush();

    [DllImport("dwmapi.dll")]
    internal static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);

    internal static Rectangle Desktop => new(GetSystemMetrics(76), GetSystemMetrics(77),
        GetSystemMetrics(78), GetSystemMetrics(79));

    internal static Point Pointer => GetCursorPos(out Point point) ? point : Point.Empty;

    internal static void SetTitleBar(nint hwnd, bool dark)
    {
        int value = dark ? 1 : 0;
        DwmSetWindowAttribute(hwnd, 20, ref value, sizeof(int));
    }

    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private static string Command => $"\"{Environment.ProcessPath}\" --tray";
    internal static bool StartsWithWindows()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return string.Equals(key?.GetValue("SnapStack") as string, Command, StringComparison.OrdinalIgnoreCase);
    }

    internal static void SetStartup(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, true);
        if (enabled) key.SetValue("SnapStack", Command);
        else if (StartsWithWindows()) key.DeleteValue("SnapStack", false);
    }
}

internal sealed class HotkeyService : IDisposable
{
    private const int Message = 0x0312;
    private readonly HwndSource _source;
    private int _id;
    private Hotkey? _current;
    internal nint Handle => _source.Handle;
    internal event Action? Pressed;

    internal HotkeyService()
    {
        _source = new(new HwndSourceParameters("SnapStack.Hotkey")
        {
            ParentWindow = new nint(-3), Width = 0, Height = 0, WindowStyle = 0
        });
        _source.AddHook(Receive);
    }

    private nint Receive(nint hwnd, int message, nint w, nint l, ref bool handled)
    {
        if (message == Message && w.ToInt32() == _id)
        {
            handled = true;
            _source.Dispatcher.InvokeAsync(() => Pressed?.Invoke());
        }
        return 0;
    }

    internal void Register(string text)
    {
        if (!Hotkey.TryParse(text, out var key))
            throw new InvalidOperationException("Use Ctrl, Alt or Win with a letter, number, Space, Print Screen or F1–F11.");
        if (_current == key) return;
        int id = _id == 1 ? 2 : 1;
        if (!Native.RegisterHotKey(Handle, id, (uint)key.Modifiers | 0x4000, (uint)KeyInterop.VirtualKeyFromKey(key.Key)))
            throw new InvalidOperationException($"{key} is unavailable. Choose a different shortcut in Settings. You can still use Capture.",
                new Win32Exception(Marshal.GetLastWin32Error()));
        if (_id != 0) Native.UnregisterHotKey(Handle, _id);
        _current = key;
        _id = id;
    }

    internal void Unregister()
    {
        if (_id != 0) Native.UnregisterHotKey(Handle, _id);
        _id = 0;
        _current = null;
    }

    public void Dispose()
    {
        Unregister();
        _source.RemoveHook(Receive);
        _source.Dispose();
    }
}
