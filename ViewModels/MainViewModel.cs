using System.ComponentModel;
using System.Globalization;
using ServiceCenterApp.Infrastructure;
using ServiceCenterApp.Services;

namespace ServiceCenterApp.ViewModels;

/// <summary>Навигация приложения; представления переключаются через шаблоны XAML.</summary>
public sealed class MainViewModel : ObservableObject
{
    private ObservableObject currentPage;
    private readonly IErrorLogger logger;
    private bool clientsLoaded;

    /// <summary>Создаёт оболочку и её команды.</summary><param name="clients">Раздел клиентов.</param><param name="dashboard">Стартовый экран.</param><param name="logger">Журнал ошибок.</param>
    public MainViewModel(ClientsViewModel clients, DashboardViewModel dashboard, IErrorLogger logger)
    {
        Clients = clients; Dashboard = dashboard; this.logger = logger;
        currentPage = dashboard;
        HomeCommand = new AsyncRelayCommand(OpenHomeAsync, ReportError, () => !IsBusy);
        ClientsCommand = new AsyncRelayCommand(OpenClientsAsync, ReportError, () => !IsBusy);
        NewClientCommand = new AsyncRelayCommand(NewClientAsync, ReportError, () => !IsBusy);
        OpenRecentCommand = new AsyncRelayCommand(OpenRecentAsync, ReportError, () => !IsBusy && Dashboard.SelectedClient != null);
        RefreshCommand = new AsyncRelayCommand(RefreshAsync, ReportError, () => !IsBusy);
        clients.PropertyChanged += ChildChanged;
        dashboard.PropertyChanged += ChildChanged;
    }

    public ClientsViewModel Clients { get; }
    public DashboardViewModel Dashboard { get; }
    public AsyncRelayCommand HomeCommand { get; }
    public AsyncRelayCommand ClientsCommand { get; }
    public AsyncRelayCommand NewClientCommand { get; }
    public AsyncRelayCommand OpenRecentCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public ObservableObject CurrentPage
    {
        get => currentPage;
        private set { if (SetProperty(ref currentPage, value)) NotifyShell(); }
    }
    public bool IsHome => CurrentPage == Dashboard;
    public bool IsClients => CurrentPage == Clients;
    public bool IsBusy => Clients.IsBusy || Dashboard.IsBusy;
    public bool IsError => IsHome ? Dashboard.IsError : Clients.IsError;
    public string StatusMessage => IsHome ? Dashboard.StatusMessage : Clients.StatusMessage;
    public string PageTitle => IsHome ? "Рабочий стол" : "Клиенты";
    public string PageSubtitle => IsHome ? "Всё нужное для начала рабочего дня" : "Контакты и карточки ваших клиентов";
    public string TodayLabel => DateTime.Today.ToString("d MMMM yyyy, dddd", CultureInfo.GetCultureInfo("ru-RU"));

    /// <summary>Проверяет закрытие с учётом активных операций и ввода.</summary>
    public bool CanClose() => !IsBusy && Clients.CanClose();

    /// <summary>Открывает рабочий стол после проверки несохранённого ввода.</summary>
    private async Task OpenHomeAsync()
    {
        if (IsClients && !Clients.TryLeave()) { NotifyShell(); return; }
        CurrentPage = Dashboard;
        await Dashboard.LoadCommand.ExecuteAsync();
    }

    /// <summary>Открывает список клиентов; повторное нажатие не сбрасывает форму.</summary>
    private async Task OpenClientsAsync()
    {
        if (IsClients) return;
        CurrentPage = Clients;
        if (!clientsLoaded)
        {
            await Clients.LoadCommand.ExecuteAsync();
            clientsLoaded = !Clients.IsError;
        }
    }

    /// <summary>Создаёт карточку из любого раздела.</summary>
    private async Task NewClientAsync()
    {
        await OpenClientsAsync();
        Clients.NewCommand.Execute(null);
    }

    /// <summary>Открывает выбранную на рабочем столе карточку в редакторе.</summary>
    private async Task OpenRecentAsync()
    {
        var client = Dashboard.SelectedClient;
        if (client == null) return;
        if (!Clients.TryLeave()) return;
        CurrentPage = Clients;
        Clients.SearchText = "";
        await Clients.LoadCommand.ExecuteAsync();
        clientsLoaded = !Clients.IsError;
        if (Clients.IsError) return;
        Clients.SelectedClient = Clients.Clients.FirstOrDefault(c => c.Id == client.Id);
    }

    /// <summary>Обновляет только активный раздел.</summary>
    private async Task RefreshAsync()
    {
        if (IsHome) await Dashboard.LoadCommand.ExecuteAsync();
        else await Clients.LoadCommand.ExecuteAsync();
    }

    /// <summary>Передаёт изменения дочерних экранов оболочке.</summary><param name="sender">Экран.</param><param name="e">Свойство.</param>
    private void ChildChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ClientsViewModel.IsBusy) or nameof(ClientsViewModel.IsDirty) or nameof(DashboardViewModel.SelectedClient)) NotifyCommands();
        if (e.PropertyName is nameof(ClientsViewModel.StatusMessage) or nameof(ClientsViewModel.IsError) or nameof(ClientsViewModel.IsBusy))
        { OnPropertyChanged(nameof(StatusMessage)); OnPropertyChanged(nameof(IsError)); OnPropertyChanged(nameof(IsBusy)); }
    }

    /// <summary>Обновляет подписи и выбранный пункт навигации.</summary>
    private void NotifyShell()
    {
        OnPropertyChanged(nameof(IsHome)); OnPropertyChanged(nameof(IsClients));
        OnPropertyChanged(nameof(PageTitle)); OnPropertyChanged(nameof(PageSubtitle));
        OnPropertyChanged(nameof(StatusMessage)); OnPropertyChanged(nameof(IsError));
        NotifyCommands();
    }

    /// <summary>Обновляет доступность навигации и быстрых действий.</summary>
    private void NotifyCommands()
    {
        HomeCommand.NotifyCanExecuteChanged(); ClientsCommand.NotifyCanExecuteChanged();
        NewClientCommand.NotifyCanExecuteChanged(); OpenRecentCommand.NotifyCanExecuteChanged(); RefreshCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Записывает непредвиденную ошибку навигации.</summary><param name="error">Ошибка.</param>
    private void ReportError(Exception error) => logger.Log(error);
}
