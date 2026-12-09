using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ServiceCenterApp.Infrastructure;
/// <summary>Сообщает WPF об изменении свойств ViewModel.</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    /// <summary>Изменяет поле и уведомляет привязку.</summary>
    /// <typeparam name = "T">Тип значения.</typeparam>
    /// <param name = "field">Поле объекта.</param><param name = "value">Новое значение.</param>
    /// <param name = "propertyName">Имя свойства, подставляемое компилятором.</param>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    /// <summary>Уведомляет об изменении зависимого свойства.</summary>
    /// <param name = "propertyName">Имя свойства.</param>
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
