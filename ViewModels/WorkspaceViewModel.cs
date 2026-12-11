using System.ComponentModel;
using ServiceCenterApp.Infrastructure;
using ServiceCenterApp.Models;
using ServiceCenterApp.Services;

namespace ServiceCenterApp.ViewModels;
/// <summary>Рабочее пространство вошедшего сотрудника с навигацией по его роли.</summary>
public sealed class WorkspaceViewModel : ScreenViewModel
{
    private ObservableObject currentPage;
    private readonly IWorkspaceDialogs dialogs;
    private readonly UserSession session;
    private readonly IUserInteraction interaction;
    private readonly IWorkspaceStateStore? stateStore;
    private readonly int userId;
    public WorkspaceState InitialState { get; }
    public AsyncRelayCommand InitializeCommand { get; }

    /// <summary>Создаёт страницы и команды навигации.</summary><param name = "clients">Клиенты.</param><param name = "facade">Фасад.</param><param name = "auth">Авторизация.</param><param name = "dialogs">Окна.</param><param name = "session">Сессия.</param><param name = "interaction">Диалоги.</param><param name = "logger">Журнал.</param>
    public WorkspaceViewModel(ClientsViewModel clients, IWorkflowFacade facade, IAuthService auth, IWorkspaceDialogs dialogs, UserSession session, IUserInteraction interaction, IErrorLogger logger, IWorkspaceStateStore? stateStore = null) : base(logger)
    {
        Clients = clients;
        this.dialogs = dialogs;
        this.session = session;
        this.interaction = interaction;
        this.stateStore = stateStore;
        userId = session.Current?.Id ?? 0;
        InitialState = stateStore?.Load(userId) ?? new();
        Overview = new(facade, dialogs, session, logger);
        Requests = new(facade, dialogs, session, logger);
        Devices = new(facade, dialogs, logger);
        Employees = new(auth, dialogs, logger);
        Reports = new(facade, dialogs, logger);
        currentPage = Overview;
        HomeCommand = Command(() => NavigateAsync(Overview), () => !ChildBusy);
        ClientsCommand = Command(() => NavigateAsync(Clients), () => CanManage && !ChildBusy);
        DevicesCommand = Command(() => NavigateAsync(Devices), () => CanUseDevices && !ChildBusy);
        RequestsCommand = Command(() => NavigateAsync(Requests), () => !ChildBusy);
        EmployeesCommand = Command(() => NavigateAsync(Employees), () => IsAdmin && !ChildBusy);
        ReportsCommand = Command(() => NavigateAsync(Reports), () => !IsCustomer && !ChildBusy);
        NewClientCommand = Command(async () =>
        {
            if (await NavigateAsync(Clients))
                Clients.NewCommand.Execute(null);
        }, () => CanManage && !ChildBusy);
        NewRequestCommand = Command(async () =>
        {
            if (!MayLeave())
                return;
            if (await dialogs.EditRequestAsync(null))
                await ReloadCurrentAsync();
        }, () => CanCreate && !ChildBusy);
        RefreshCommand = Command(ReloadCurrentAsync, () => !ChildBusy);
        PasswordCommand = Command(dialogs.ChangePasswordAsync, () => !ChildBusy);
        AboutCommand = ActionCommand(interaction.ShowAbout, () => !ChildBusy);
        HelpCommand = ActionCommand(dialogs.ShowHelp, () => !ChildBusy);
        LogoutCommand = ActionCommand(() =>
        {
            if (CanClose())
                LogoutRequested?.Invoke();
        }, () => !ChildBusy);
        foreach (var page in new ObservableObject[]
        {
            Overview,
            Clients,
            Requests,
            Devices,
            Employees,
            Reports
        }

        )
            page.PropertyChanged += PageChanged;
        InitializeCommand = Command(async () =>
        {
            Clients.SearchText = InitialState.ClientSearch ?? "";
            Devices.SearchText = InitialState.DeviceSearch ?? "";
            Requests.SearchText = InitialState.RequestSearch ?? "";
            Requests.SelectedStatus = InitialState.RequestStatus;
            ObservableObject page = InitialState.Page switch
            {
                "Clients" when CanManage => Clients,
                "Devices" when CanUseDevices => Devices,
                "Requests" => Requests,
                "Employees" when IsAdmin => Employees,
                "Reports" when !IsCustomer => Reports,
                _ => Overview
            };
            await NavigateAsync(page);
        });
    }

    public ClientsViewModel Clients { get; }
    public OverviewViewModel Overview { get; }
    public RequestsViewModel Requests { get; }
    public DevicesViewModel Devices { get; }
    public EmployeesViewModel Employees { get; }
    public ReportsViewModel Reports { get; }

    public ObservableObject CurrentPage
    {
        get => currentPage;
        private set
        {
            if (SetProperty(ref currentPage, value))
            {
                foreach (var name in new[]
                {
                    nameof(IsHome),
                    nameof(IsClients),
                    nameof(IsDevices),
                    nameof(IsRequests),
                    nameof(IsEmployees),
                    nameof(IsReports),
                    nameof(PageTitle),
                    nameof(PageSubtitle),
                    nameof(ActiveStatus),
                    nameof(ActiveError)
                }

                )
                    OnPropertyChanged(name);
            }
        }
    }

    public bool IsHome => CurrentPage == Overview;
    public bool IsClients => CurrentPage == Clients;
    public bool IsDevices => CurrentPage == Devices;
    public bool IsRequests => CurrentPage == Requests;
    public bool IsEmployees => CurrentPage == Employees;
    public bool IsReports => CurrentPage == Reports;
    public bool CanManage => session.Current != null && WorkflowRules.IsCoordinator(session.Current.Role);
    public bool IsAdmin => session.Current?.Role == UserRole.Administrator;
    public bool IsCustomer => session.Current?.Role == UserRole.Customer;
    public bool IsStaff => !IsCustomer;
    public bool CanUseDevices => CanManage || IsCustomer;
    public bool CanCreate => CanManage || IsCustomer;
    public string RequestNavLabel => IsCustomer ? "Мои заявки" : "Заявки";
    public string DeviceNavLabel => IsCustomer ? "Мой инструмент" : "Инструменты";
    public string NewRequestLabel => IsCustomer ? "Оставить заявку" : "Заявка от клиента";
    public string UserName => session.Current?.DisplayName ?? "";
    public string RoleName => session.Current == null ? "" : Labels.Role(session.Current.Role);
    public string PageTitle => IsHome ? (IsCustomer ? "Мой сервис" : "Рабочий стол") : IsClients ? "Клиенты" : IsDevices ? DeviceNavLabel : IsRequests ? RequestNavLabel : IsEmployees ? "Сотрудники" : "Отчёты";
    public string PageSubtitle => IsCustomer ? "Только ваши инструменты и обращения. Для актуального статуса нажмите «Обновить»." : IsHome ? "Ремонт инструментов · приём, диагностика, выдача" : IsClients ? "Контакты и карточки клиентов" : IsDevices ? "Инструменты и их владельцы" : IsRequests ? (CanManage ? "Отправленные обращения и принятые инструменты" : "Назначенные вам ремонты") : IsEmployees ? "Учётные записи и роли сотрудников" : "Показатели по периоду обращений";
    public string TodayLabel => DateTime.Today.ToString("d MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("ru-RU"));
    public string ActiveStatus => IsError ? StatusMessage : IsClients ? Clients.StatusMessage : CurrentPage is ScreenViewModel screen ? screen.StatusMessage : StatusMessage;
    public bool ActiveError => IsError || (IsClients ? Clients.IsError : CurrentPage is ScreenViewModel screen && screen.IsError);
    public bool ChildBusy => Clients.IsBusy || new ScreenViewModel[]
    {
        Overview,
        Requests,
        Devices,
        Employees,
        Reports
    }.Any(x => x.IsBusy);
    public AsyncRelayCommand HomeCommand { get; }
    public AsyncRelayCommand ClientsCommand { get; }
    public AsyncRelayCommand DevicesCommand { get; }
    public AsyncRelayCommand RequestsCommand { get; }
    public AsyncRelayCommand EmployeesCommand { get; }
    public AsyncRelayCommand ReportsCommand { get; }
    public AsyncRelayCommand NewClientCommand { get; }
    public AsyncRelayCommand NewRequestCommand { get; }
    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand PasswordCommand { get; }
    public RelayCommand AboutCommand { get; }
    public RelayCommand HelpCommand { get; }
    public RelayCommand LogoutCommand { get; }

    public event Action? LogoutRequested;
    /// <summary>Проверяет закрытие окна с учётом всех выполняющихся операций.</summary>
    public bool CanClose() => !IsBusy && !ChildBusy && Clients.CanClose();
    /// <summary>Сохраняет положение и фильтры без запоминания входа.</summary><param name = "width">Ширина.</param><param name = "height">Высота.</param><param name = "maximized">Развёрнуто.</param>
    public void SaveUiState(double width, double height, bool maximized) => stateStore?.Save(userId, new(width, height, maximized, IsClients ? "Clients" : IsDevices ? "Devices" : IsRequests ? "Requests" : IsEmployees ? "Employees" : IsReports ? "Reports" : "Home", Clients.SearchText, Devices.SearchText, Requests.SearchText, Requests.SelectedStatus));
    /// <summary>Подтверждает отказ от ввода клиента перед сменой раздела.</summary>
    private bool MayLeave() => !ChildBusy && (!IsClients || Clients.TryLeave());
    /// <summary>Переходит на страницу, перечитывая её данные.</summary><param name = "page">Страница.</param>
    private async Task<bool> NavigateAsync(ObservableObject page)
    {
        if (!MayLeave())
            return false;
        CurrentPage = page;
        await ReloadCurrentAsync();
        return true;
    }

    /// <summary>Обновляет активный раздел.</summary>
    private async Task ReloadCurrentAsync()
    {
        if (IsHome)
            await Overview.LoadCommand.ExecuteAsync();
        else if (IsClients)
            await Clients.LoadCommand.ExecuteAsync();
        else if (IsDevices)
            await Devices.LoadCommand.ExecuteAsync();
        else if (IsRequests)
            await Requests.LoadCommand.ExecuteAsync();
        else if (IsEmployees)
            await Employees.LoadCommand.ExecuteAsync();
        else
            await Reports.LoadCommand.ExecuteAsync();
        OnPropertyChanged(nameof(ActiveStatus));
        OnPropertyChanged(nameof(ActiveError));
    }

    /// <summary>Передаёт статус дочерней операции в строку состояния.</summary><param name = "sender">Страница.</param><param name = "e">Свойство.</param>
    private void PageChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(ActiveStatus));
        OnPropertyChanged(nameof(ActiveError));
        OnPropertyChanged(nameof(ChildBusy));
    }
}
