using System.Threading;
using System.Windows;
using SnapStack.UI;

namespace SnapStack;

public partial class App : Application
{
    private Mutex? _gate;
    private EventWaitHandle? _wake;
    private RegisteredWaitHandle? _listener;
    private Controller? _controller;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        const string instance = @"Local\SnapStack-46D76F7B-7A92-46CA-A948-6725A9D09E0E";
        _gate = new Mutex(true, instance, out bool first);
        _wake = new EventWaitHandle(false, EventResetMode.AutoReset, instance + "-show");
        if (!first)
        {
            _wake.Set();
            Shutdown();
            return;
        }
        _listener = ThreadPool.RegisterWaitForSingleObject(_wake, (_, _) =>
            Dispatcher.InvokeAsync(() => _controller?.Activate()), null, Timeout.Infinite, false);
        try
        {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SnapStack");
            var store = new SettingsStore(folder);
            _controller = new Controller(store);
            _controller.Start(e.Args.Contains("--tray", StringComparer.OrdinalIgnoreCase));
        }
        catch (Exception error)
        {
            MessageBox.Show("SnapStack couldn't start. " + error.Message, "SnapStack", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _controller?.Dispose();
        _listener?.Unregister(null);
        _wake?.Dispose();
        _gate?.Dispose();
        base.OnExit(e);
    }
}
