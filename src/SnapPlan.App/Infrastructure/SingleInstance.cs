namespace SnapPlan.App.Infrastructure;

/// <summary>
/// One running copy per user session (named mutex). A second launch signals the first one
/// through a named event, which raises <see cref="CaptureRequested"/> (on a thread-pool thread).
/// </summary>
internal sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Local\SnapPlan.SingleInstance.6F1C2B7E";
    private const string EventName = @"Local\SnapPlan.Capture.6F1C2B7E";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _event;
    private readonly RegisteredWaitHandle _wait;

    private SingleInstance(Mutex mutex, EventWaitHandle signal)
    {
        _mutex = mutex;
        _event = signal;
        _wait = ThreadPool.RegisterWaitForSingleObject(
            _event, (_, _) => CaptureRequested?.Invoke(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public event Action? CaptureRequested;

    /// <summary>Returns the instance owner, or null if another copy is already running (it has been signalled).</summary>
    public static SingleInstance? TryAcquire()
    {
        var mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (createdNew)
            return new SingleInstance(mutex, new EventWaitHandle(false, EventResetMode.AutoReset, EventName));

        mutex.Dispose();
        SignalRunningInstance();
        return null;
    }

    private static void SignalRunningInstance()
    {
        // The first copy creates the event right after the mutex; allow a short window for that.
        for (int attempt = 0; attempt < 20; attempt++)
        {
            if (EventWaitHandle.TryOpenExisting(EventName, out var signal))
            {
                // Let the running copy bring its overlay to the foreground.
                NativeMethods.AllowSetForegroundWindow(NativeMethods.ASFW_ANY);
                using (signal)
                    signal.Set();
                return;
            }
            Thread.Sleep(50);
        }
    }

    public void Dispose()
    {
        _wait.Unregister(null);
        _event.Dispose();
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
