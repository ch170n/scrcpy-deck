using ScrcpyDeck.Interop;

namespace ScrcpyDeck.Services;

/// <summary>
/// Coordinates single-instance enforcement using a named per-session Mutex and an
/// EventWaitHandle so subsequent launches wake the active instance instead of
/// spawning duplicate background tray icons.
/// </summary>
public sealed class SingleInstanceService : IDisposable
{
    public const string DefaultMutexName = @"Local\ScrcpyDeck_SingleInstance_Mutex_v1";
    public const string DefaultActivateEventName = @"Local\ScrcpyDeck_ActivateInstance_Event_v1";

    private readonly string _mutexName;
    private readonly string _activateEventName;

    private Mutex? _mutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _registeredWait;
    private bool _ownsMutex;
    private int _disposed;

    public event Action? ActivateRequested;

    public SingleInstanceService(
        string mutexName = DefaultMutexName,
        string activateEventName = DefaultActivateEventName)
    {
        _mutexName = mutexName;
        _activateEventName = activateEventName;
    }

    public bool TryAcquirePrimaryInstance()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        var mutex = new Mutex(initiallyOwned: true, _mutexName, out bool createdNew);
        bool owns = createdNew;

        if (!owns)
        {
            try
            {
                owns = mutex.WaitOne(0, false);
            }
            catch (AbandonedMutexException)
            {
                owns = true;
            }
        }

        if (!owns)
        {
            try
            {
                NativeMethods.AllowSetForegroundWindow(NativeConstants.ASFW_ANY);
                using var evt = new EventWaitHandle(false, EventResetMode.AutoReset, _activateEventName);
                evt.Set();
            }
            catch
            {
                // Ignore inter-process wake failure; second instance still exits cleanly
            }

            mutex.Dispose();
            return false;
        }

        _mutex = mutex;
        _ownsMutex = true;

        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, _activateEventName);
        _registeredWait = ThreadPool.RegisterWaitForSingleObject(
            _activateEvent,
            static (state, timedOut) =>
            {
                if (!timedOut && state is SingleInstanceService self && Volatile.Read(ref self._disposed) == 0)
                {
                    self.ActivateRequested?.Invoke();
                }
            },
            this,
            Timeout.Infinite,
            executeOnlyOnce: false);

        return true;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        var wait = Interlocked.Exchange(ref _registeredWait, null);
        try
        {
            wait?.Unregister(null);
        }
        catch
        {
            // Ignore shutdown races
        }

        Interlocked.Exchange(ref _activateEvent, null)?.Dispose();

        var mutex = Interlocked.Exchange(ref _mutex, null);
        if (mutex is not null)
        {
            if (_ownsMutex)
            {
                try
                {
                    mutex.ReleaseMutex();
                }
                catch (ApplicationException)
                {
                    // Mutex was owned by a different thread during abnormal shutdown
                }
                _ownsMutex = false;
            }

            mutex.Dispose();
        }
    }
}
