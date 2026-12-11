using System.Data;
using ServiceCenterApp.Services;

namespace ServiceCenterApp.Infrastructure;
/// <summary>Общая обработка асинхронных действий и понятных сообщений.</summary>
public abstract class ScreenViewModel : ObservableObject
{
    private readonly IErrorLogger logger;
    private readonly List<Action> commandNotifications = new();
    private bool isBusy, isError;
    private string statusMessage = "Готово к работе.";
    /// <summary>Создаёт экран.</summary><param name = "logger">Журнал ошибок.</param>
    protected ScreenViewModel(IErrorLogger logger)
    {
        this.logger = logger;
        PropertyChanged += (_, _) =>
        {
            foreach (var notify in commandNotifications.ToArray())
                notify();
        };
    }

    public bool IsBusy
    {
        get => isBusy;
        protected set
        {
            if (SetProperty(ref isBusy, value))
            {
                OnPropertyChanged(nameof(IsNotBusy));
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
    }

    public bool IsNotBusy => !IsBusy;
    public bool IsError { get => isError; protected set => SetProperty(ref isError, value); }
    public string StatusMessage { get => statusMessage; protected set => SetProperty(ref statusMessage, value); }
    public virtual bool IsEmpty => false;

    /// <summary>Создаёт защищённую асинхронную команду.</summary><param name = "action">Действие.</param><param name = "canExecute">Дополнительное условие.</param>
    protected AsyncRelayCommand Command(Func<Task> action, Func<bool>? canExecute = null)
    {
        var cmd = new AsyncRelayCommand(async () =>
        {
            IsBusy = true;
            IsError = false;
            try
            {
                await action();
            }
            finally
            {
                IsBusy = false;
            }
        }, ReportError, () => !IsBusy && (canExecute?.Invoke() ?? true));
        commandNotifications.Add(cmd.NotifyCanExecuteChanged);
        return cmd;
    }

    /// <summary>Создаёт синхронную команду.</summary><param name = "action">Действие.</param><param name = "canExecute">Условие.</param>
    protected RelayCommand ActionCommand(Action action, Func<bool>? canExecute = null)
    {
        var cmd = new RelayCommand(action, () => !IsBusy && (canExecute?.Invoke() ?? true));
        commandNotifications.Add(cmd.NotifyCanExecuteChanged);
        return cmd;
    }

    /// <summary>Показывает обычную ошибку ввода прямо в форме без исключения и записи секрета в журнал.</summary><param name = "message">Понятная подсказка.</param>
    protected void ShowValidationError(string message)
    {
        IsError = true;
        StatusMessage = message;
    }

    /// <summary>Показывает ошибку и сохраняет технические детали в журнале.</summary><param name = "error">Исключение.</param>
    protected void ReportError(Exception error)
    {
        logger.Log(error);
        IsError = true;
        StatusMessage = error is ArgumentException or UnauthorizedAccessException or DBConcurrencyException ? error.Message : "Операция не выполнена. Проверьте подключение к SQL Server и повторите. Подробности сохранены в журнале приложения.";
    }
}

/// <summary>Основание редактора, который закрывается только после успешного сохранения.</summary>
public abstract class EditorViewModel : ScreenViewModel
{
    /// <summary>Создаёт редактор.</summary><param name = "logger">Журнал.</param>
    protected EditorViewModel(IErrorLogger logger) : base(logger)
    {
    }

    public bool WasSaved { get; private set; }
    public abstract bool IsDirty { get; }

    public event Action? Saved;
    /// <summary>Сообщает представлению об успешном сохранении.</summary>
    protected void Finish()
    {
        WasSaved = true;
        Saved?.Invoke();
    }
}
