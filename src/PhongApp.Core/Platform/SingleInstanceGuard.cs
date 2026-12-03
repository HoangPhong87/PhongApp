using System.Diagnostics.CodeAnalysis;

namespace PhongApp.Core.Platform;

/// <summary>
/// Ensures one running instance per Windows session. A second launch signals the first one
/// (<see cref="ActivationRequested"/>) and exits.
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _activateEvent;
    private readonly RegisteredWaitHandle _registration;
    private bool _disposed;

    private SingleInstanceGuard(Mutex mutex, EventWaitHandle activateEvent)
    {
        _mutex = mutex;
        _activateEvent = activateEvent;
        _registration = ThreadPool.RegisterWaitForSingleObject(
            activateEvent, (_, _) => ActivationRequested?.Invoke(this, EventArgs.Empty), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Raised on a thread-pool thread; the host must dispatch to the UI thread.</summary>
    public event EventHandler? ActivationRequested;

    // 🔵 Intent: Named mutex "Local\{appId}" — existence (not ownership) marks the first instance, so the guard has no
    //    thread affinity and Dispose works from any thread. 🟡 The activation event is created only by the owner.
    public static bool TryAcquire(string appId, [NotNullWhen(true)] out SingleInstanceGuard? guard)
    {
        ValidateAppId(appId);
        guard = null;
        var mutex = new Mutex(initiallyOwned: false, MutexName(appId), out var createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            return false;
        }

        var activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName(appId));
        guard = new SingleInstanceGuard(mutex, activateEvent);
        return true;
    }

    // 🔵 Intent: Second instance wakes the first; false (no throw) when there is no first instance to signal.
    public static bool SignalFirstInstance(string appId)
    {
        ValidateAppId(appId);
        if (!EventWaitHandle.TryOpenExisting(EventName(appId), out var activateEvent))
        {
            return false;
        }

        using (activateEvent)
        {
            return activateEvent.Set();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _registration.Unregister(null);
        _activateEvent.Dispose();
        _mutex.Dispose();
    }

    private static string MutexName(string appId) => $@"Local\{appId}";

    private static string EventName(string appId) => $@"Local\{appId}.activate";

    private static void ValidateAppId(string appId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);
        if (appId.Contains('\\', StringComparison.Ordinal))
        {
            throw new ArgumentException("App id must not contain '\\'.", nameof(appId));
        }
    }
}
