using System.Windows;
using System.Windows.Threading;
using EskizShot.App.Infrastructure;

namespace EskizShot.App;

public partial class App : Application
{
    private SingleInstance? _singleInstance;
    private AppController? _controller;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = SingleInstance.TryAcquire();
        if (_singleInstance is null)
        {
            // Another copy is running: it has been asked to capture. Nothing else to do here.
            Shutdown();
            return;
        }

        Log.Info($"Starting EskizShot {typeof(App).Assembly.GetName().Version}");
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log.Error("Unhandled exception", args.ExceptionObject as Exception);

        _controller = new AppController(exit: Shutdown);
        _singleInstance.CaptureRequested += () => Dispatcher.BeginInvoke(() => _controller.RequestCapture(CaptureSource.SecondInstance));
        _controller.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _controller?.Dispose();
        _singleInstance?.Dispose();
        if (_controller is not null)
            Log.Info("Exited");
        base.OnExit(e);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // A tray utility should survive a single failed action.
        Log.Error("Unhandled UI exception", e.Exception);
        e.Handled = true;
    }
}
