using System.Windows.Input;

namespace ServiceCenterApp.Infrastructure;
/// <summary>Асинхронная команда с защитой от повторного запуска и обработкой ошибок.</summary>
public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<Task> execute;
    private readonly Func<bool> canExecute;
    private readonly Action<Exception> onError;
    private bool isRunning;
    /// <summary>Создаёт команду.</summary>
    /// <param name = "execute">Асинхронная операция.</param>
    /// <param name = "onError">Обработчик исключений.</param>
    /// <param name = "canExecute">Условие доступности.</param>
    public AsyncRelayCommand(Func<Task> execute, Action<Exception> onError, Func<bool>? canExecute = null)
    {
        this.execute = execute;
        this.onError = onError;
        this.canExecute = canExecute ?? (() => true);
    }

    public event EventHandler? CanExecuteChanged;
    /// <summary>Проверяет доступность команды.</summary><param name = "parameter">Не используется.</param>
    public bool CanExecute(object? parameter) => !isRunning && canExecute();
    /// <summary>Адаптирует асинхронную операцию к интерфейсу ICommand.</summary>
    /// <param name = "parameter">Не используется.</param>
    public async void Execute(object? parameter) => await ExecuteAsync();
    /// <summary>Выполняет операцию; доступен также для модульных тестов.</summary>
    public async Task ExecuteAsync()
    {
        if (!CanExecute(null))
            return;
        isRunning = true;
        NotifyCanExecuteChanged();
        try
        {
            await execute();
        }
        catch (Exception ex)
        {
            onError(ex);
        }
        finally
        {
            isRunning = false;
            NotifyCanExecuteChanged();
        }
    }

    /// <summary>Обновляет доступность привязанных кнопок.</summary>
    public void NotifyCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
