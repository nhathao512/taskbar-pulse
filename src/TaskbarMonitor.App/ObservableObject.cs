using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TaskbarMonitor.App;

/// <summary>
/// Lớp gốc của các ViewModel. Giao diện "bind" vào thuộc tính và tự vẽ lại khi PropertyChanged được phát,
/// tương tự state trong React.
/// </summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (!EqualityComparer<T>.Default.Equals(field, value))
        {
            field = value;
            OnPropertyChanged(propertyName);
        }
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
