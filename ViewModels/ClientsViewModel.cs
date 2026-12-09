using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using ServiceCenterApp.Infrastructure;
using ServiceCenterApp.Models;
using ServiceCenterApp.Services;

namespace ServiceCenterApp.ViewModels;
/// <summary>Состояние и команды раздела клиентов. Не обращается к элементам окна.</summary>
public sealed class ClientsViewModel : ObservableObject, INotifyDataErrorInfo
{
    private readonly IClientService service;
    private readonly IUserInteraction interaction;
    private readonly IErrorLogger logger;
    private Client? selectedClient;
    private Client? original;
    private string fullName = "", phone = "", searchText = "";
    private string statusMessage = "Нажмите «Обновить», чтобы загрузить клиентов.";
    private bool isBusy, isError, nameTouched, phoneTouched;
    /// <summary>Создаёт ViewModel с заменяемыми службами.</summary>
    /// <param name = "service">Работа с клиентами.</param>
    /// <param name = "interaction">Диалоги.</param>
    /// <param name = "logger">Журнал ошибок.</param>
    public ClientsViewModel(IClientService service, IUserInteraction interaction, IErrorLogger logger)
    {
        this.service = service;
        this.interaction = interaction;
        this.logger = logger;
        LoadCommand = new AsyncRelayCommand(LoadAsync, ReportError, () => !IsBusy);
        SaveCommand = new AsyncRelayCommand(SaveAsync, ReportError, () => !IsBusy && !HasErrors && IsDirty);
        NewCommand = new RelayCommand(NewClient, () => !IsBusy);
        CancelCommand = new RelayCommand(CancelEdit, () => !IsBusy && IsDirty);
        ResetSearchCommand = new AsyncRelayCommand(ResetSearchAsync, ReportError, () => !IsBusy);
        AboutCommand = new RelayCommand(interaction.ShowAbout, () => !IsBusy);
    }

    public ObservableCollection<Client> Clients { get; } = new();
    public AsyncRelayCommand LoadCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }
    public AsyncRelayCommand ResetSearchCommand { get; }
    public RelayCommand NewCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand AboutCommand { get; }

    public Client? SelectedClient
    {
        get => selectedClient;
        set
        {
            if (SetProperty(ref selectedClient, value))
                LoadEditor(value);
        }
    }

    public string FullName
    {
        get => fullName;
        set
        {
            if (SetProperty(ref fullName, value ?? ""))
            {
                nameTouched = true;
                NotifyEditorChanged();
            }
        }
    }

    public string Phone
    {
        get => phone;
        set
        {
            if (SetProperty(ref phone, value ?? ""))
            {
                phoneTouched = true;
                NotifyEditorChanged();
            }
        }
    }

    public string SearchText { get => searchText; set => SetProperty(ref searchText, value ?? ""); }
    public string StatusMessage { get => statusMessage; private set => SetProperty(ref statusMessage, value); }

    public bool IsError
    {
        get => isError;
        private set
        {
            if (SetProperty(ref isError, value))
                OnPropertyChanged(nameof(IsEmpty));
        }
    }

    public bool IsBusy
    {
        get => isBusy;
        private set
        {
            if (!SetProperty(ref isBusy, value))
                return;
            OnPropertyChanged(nameof(IsNotBusy));
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(IsListEnabled));
            NotifyCommands();
        }
    }

    public bool IsNotBusy => !IsBusy;
    public bool IsListEnabled => !IsBusy && !IsDirty;
    public bool IsDirty => FullName != (original?.FullName ?? "") || Phone != (original?.Phone ?? "");
    public string EditorTitle => original is null ? "Новый клиент" : $"Клиент № {original.Id}";
    public string NameError => ClientValidator.NameError(FullName);
    public string PhoneError => ClientValidator.PhoneError(Phone);
    public bool HasErrors => NameError.Length > 0 || PhoneError.Length > 0;
    public string CountText => $"В списке: {Clients.Count}";
    public bool IsEmpty => Clients.Count == 0 && !IsBusy && !IsError;
    public string EmptyTitle => string.IsNullOrWhiteSpace(SearchText) ? "Здесь будут ваши клиенты" : "Совпадений нет";
    public string EmptyDescription => string.IsNullOrWhiteSpace(SearchText) ? "Добавьте первую карточку. Для начала нужны только имя и телефон." : "Попробуйте другую часть имени или номера телефона.";
    public string DisplayNameError => nameTouched ? NameError : "";
    public string DisplayPhoneError => phoneTouched ? PhoneError : "";
    public string SaveButtonText => original is null ? "Добавить клиента" : "Сохранить изменения";
    public string EditorSubtitle => original is null ? "Начнём с самого важного" : $"Карточка КЛ-{original.Id:0000}";

    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;
    /// <summary>Возвращает ошибки поля для стандартной валидации WPF.</summary>
    /// <param name = "propertyName">Имя поля или null для всех ошибок.</param>
    public IEnumerable GetErrors(string? propertyName)
    {
        string[] errors = propertyName switch
        {
            nameof(FullName) => [DisplayNameError],
            nameof(Phone) => [DisplayPhoneError],
            null or "" => [DisplayNameError, DisplayPhoneError],
            _ => []
        };
        return errors.Where(x => x.Length > 0).ToArray();
    }

    /// <summary>Проверяет возможность закрыть окно без потери ввода.</summary>
    public bool CanClose() => !IsBusy && (!IsDirty || interaction.ConfirmDiscardChanges());
    /// <summary>Подтверждает выход из раздела и отменяет только несохранённый ввод.</summary>
    public bool TryLeave()
    {
        if (IsBusy || !MayDiscard())
            return false;
        LoadEditor(original);
        return true;
    }

    /// <summary>Загружает список, сохраняя форму при отмене или сбое.</summary>
    private async Task LoadAsync()
    {
        if (!MayDiscard())
            return;
        IsBusy = true;
        IsError = false;
        StatusMessage = "Загрузка клиентов...";
        try
        {
            var items = await service.GetClientsAsync(SearchText);
            ReplaceClients(items, null);
            StatusMessage = items.Count == 0 ? "Клиенты не найдены. Можно добавить новую карточку." : $"Загружено клиентов: {items.Count}.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Сбрасывает фильтр и загружает список.</summary>
    private async Task ResetSearchAsync()
    {
        if (!MayDiscard())
            return;
        // Отказ от изменений уже подтверждён; повторный вопрос не требуется.
        LoadEditor(SelectedClient);
        SearchText = "";
        await LoadAsync();
    }

    /// <summary>Сохраняет карточку; сбой последующей загрузки не приводит к повторному добавлению.</summary>
    private async Task SaveAsync()
    {
        IsBusy = true;
        IsError = false;
        StatusMessage = "Сохранение клиента...";
        try
        {
            var saved = await service.SaveClientAsync(new Client(original?.Id ?? 0, FullName, Phone));
            LoadEditor(saved);
            try
            {
                var items = await service.GetClientsAsync(SearchText);
                ReplaceClients(items, saved);
                StatusMessage = items.Any(c => c.Id == saved.Id) ? $"Клиент № {saved.Id} сохранён." : $"Клиент № {saved.Id} сохранён, но не подходит под поиск. Нажмите «Сбросить поиск».";
            }
            catch (Exception ex)
            {
                logger.Log(ex);
                IsError = true;
                StatusMessage = $"Клиент № {saved.Id} сохранён, но список не обновился. Нажмите «Обновить».";
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Обновляет отображаемую коллекцию после успешного запроса.</summary>
    /// <param name = "items">Новый список.</param><param name = "prefer">Карточка, которую следует выбрать.</param>
    private void ReplaceClients(IReadOnlyList<Client> items, Client? prefer)
    {
        SelectedClient = null;
        Clients.Clear();
        foreach (var item in items)
            Clients.Add(item);
        var selected = items.FirstOrDefault(c => c.Id == prefer?.Id);
        SelectedClient = selected;
        LoadEditor(selected);
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyDescription));
    }

    /// <summary>Создаёт чистую форму, предварительно подтверждая отказ от изменений.</summary>
    private void NewClient()
    {
        if (!MayDiscard())
            return;
        SelectedClient = null;
        LoadEditor(null);
        IsError = false;
        StatusMessage = "Введите Ф. И. О. и телефон нового клиента.";
    }

    /// <summary>Возвращает сохранённые значения карточки.</summary>
    private void CancelEdit()
    {
        if (!MayDiscard())
            return;
        LoadEditor(original);
        IsError = false;
        StatusMessage = "Несохранённые изменения отменены.";
    }

    /// <summary>Заполняет форму без последовательного промежуточного изменения её полей.</summary>
    /// <param name = "client">Сохранённая карточка или null.</param>
    private void LoadEditor(Client? client)
    {
        original = client;
        nameTouched = phoneTouched = false;
        fullName = client?.FullName ?? "";
        phone = client?.Phone ?? "";
        OnPropertyChanged(nameof(FullName));
        OnPropertyChanged(nameof(Phone));
        OnPropertyChanged(nameof(EditorTitle));
        OnPropertyChanged(nameof(EditorSubtitle));
        OnPropertyChanged(nameof(SaveButtonText));
        NotifyEditorChanged();
    }

    /// <summary>Проверяет согласие пользователя на сброс ввода.</summary>
    private bool MayDiscard() => !IsDirty || interaction.ConfirmDiscardChanges();
    /// <summary>Уведомляет об ошибках и зависимых свойствах формы.</summary>
    private void NotifyEditorChanged()
    {
        OnPropertyChanged(nameof(NameError));
        OnPropertyChanged(nameof(PhoneError));
        OnPropertyChanged(nameof(DisplayNameError));
        OnPropertyChanged(nameof(DisplayPhoneError));
        OnPropertyChanged(nameof(HasErrors));
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(IsListEnabled));
        ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(nameof(FullName)));
        ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(nameof(Phone)));
        NotifyCommands();
    }

    /// <summary>Обновляет доступность действий после изменения формы или состояния загрузки.</summary>
    private void NotifyCommands()
    {
        LoadCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
        ResetSearchCommand.NotifyCanExecuteChanged();
        NewCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
        AboutCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Показывает понятную ошибку, оставляя введённые данные в форме.</summary>
    /// <param name = "exception">Ошибка операции.</param>
    private void ReportError(Exception exception)
    {
        logger.Log(exception);
        IsError = true;
        StatusMessage = exception is ArgumentException ? exception.Message : "Не удалось выполнить операцию. Проверьте SQL Server, Server.txt и базу ServiceCenterAppDb, затем повторите. Подробности: %LOCALAPPDATA%/ServiceCenterApp/errors.log.";
    }
}
