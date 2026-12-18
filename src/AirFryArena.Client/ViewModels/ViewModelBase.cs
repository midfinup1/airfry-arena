using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace AirFryArena.Client.ViewModels;

public abstract class ViewModelBase : INotifyPropertyChanged, IDisposable
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public bool IsDisposed { get; private set; }

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string property = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        Changed(property);
        return true;
    }

    protected void Changed(string property) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));

    public void Dispose()
    {
        if (IsDisposed) return;
        IsDisposed = true;
        OnDisposing();
        GC.SuppressFinalize(this);
    }

    protected virtual void OnDisposing() { }
}
