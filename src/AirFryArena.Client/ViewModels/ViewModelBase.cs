using ReactiveUI;

namespace AirFryArena.Client.ViewModels;

// Экран хранит свои подписки и освобождает их, когда навигация уходит с него.
public abstract class ViewModelBase : ReactiveObject, IDisposable
{
    private readonly List<IDisposable> _subscriptions = [];
    private bool _disposed;

    protected T Track<T>(T subscription) where T : IDisposable
    {
        if (_disposed)
            subscription.Dispose();
        else
            _subscriptions.Add(subscription);
        return subscription;
    }

    public bool IsDisposed => _disposed;

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        OnDisposing();
        foreach (var subscription in _subscriptions)
            subscription.Dispose();
        _subscriptions.Clear();
        GC.SuppressFinalize(this);
    }

    protected virtual void OnDisposing()
    {
    }
}
