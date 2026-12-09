using System.Windows.Input;

namespace ServiceCenterApp.Infrastructure;
/// <summary>Связывает кнопку XAML с синхронным действием ViewModel.</summary>
public sealed class RelayCommand : ICommand
{
    private readonly Action execute;
    private readonly Func<bool> canExecute;
    /// <summary>Создаёт команду.</summary>
    /// <param name = "execute">Действие.</param><param name = "canExecute">Условие доступности.</param>
    public RelayCommand(Action execute, Func<bool>? canExecute = null)
    {
        this.execute = execute;
        this.canExecute = canExecute ?? (() => true);
    }

    public event EventHandler? CanExecuteChanged;
    /// <summary>Проверяет доступность команды.</summary><param name = "parameter">Не используется.</param>
    public bool CanExecute(object? parameter) => canExecute();
    /// <summary>Выполняет доступную команду.</summary><param name = "parameter">Не используется.</param>
    public void Execute(object? parameter)
    {
        if (CanExecute(parameter))
            execute();
    }

    /// <summary>Обновляет доступность привязанных кнопок.</summary>
    public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
