using System.Collections.ObjectModel;
using ServiceCenterApp.Infrastructure;
using ServiceCenterApp.Models;
using ServiceCenterApp.Services;

namespace ServiceCenterApp.ViewModels;
/// <summary>Список заявок с поиском, фильтром и отдельной карточкой.</summary>
public sealed class RequestsViewModel : ScreenViewModel
{
    private readonly IWorkflowFacade facade;
    private readonly IWorkspaceDialogs dialogs;
    private string search = "";
    private RepairStatus? status;
    private RepairRequest? selected;
    /// <summary>Создаёт список заявок.</summary><param name = "facade">Операции.</param><param name = "dialogs">Окна.</param><param name = "session">Сессия.</param><param name = "logger">Журнал.</param>
    public RequestsViewModel(IWorkflowFacade facade, IWorkspaceDialogs dialogs, UserSession session, IErrorLogger logger) : base(logger)
    {
        this.facade = facade;
        this.dialogs = dialogs;
        CanCreate = session.Current != null && (WorkflowRules.IsCoordinator(session.Current.Role) || session.Current.Role == UserRole.Customer);
        LoadCommand = Command(LoadAsync);
        NewCommand = Command(async () =>
        {
            if (await dialogs.EditRequestAsync(null))
                await LoadAsync();
        }, () => CanCreate);
        OpenCommand = Command(async () =>
        {
            if (Selected != null)
            {
                await dialogs.EditRequestAsync(Selected.Id);
                await LoadAsync();
            }
        }, () => Selected != null);
        HistoryCommand = Command(async () =>
        {
            if (Selected != null)
                await dialogs.ShowHistoryAsync(Selected.Id);
        }, () => Selected != null);
        PrintCommand = Command(async () =>
        {
            if (Selected != null)
                await dialogs.PrintRequestAsync(Selected.Id);
        }, () => Selected != null);
    }

    public ObservableCollection<RepairRequest> Items { get; } = new();
    public Choice<RepairStatus?>[] Filters => new[]
    {
        new Choice<RepairStatus?>(null, "Все статусы")
    }.Concat(Labels.Statuses.Select(x => new Choice<RepairStatus?>(x.Value, x.Name))).ToArray();
    public string SearchText { get => search; set => SetProperty(ref search, value); }
    public RepairStatus? SelectedStatus { get => status; set => SetProperty(ref status, value); }
    public RepairRequest? Selected { get => selected; set => SetProperty(ref selected, value); }
    public bool CanCreate { get; }
    public string CountText => $"Заявок: {Items.Count}";
    public override bool IsEmpty => Items.Count == 0 && !IsBusy && !IsError;
    public AsyncRelayCommand LoadCommand { get; }
    public AsyncRelayCommand NewCommand { get; }
    public AsyncRelayCommand OpenCommand { get; }
    public AsyncRelayCommand HistoryCommand { get; }
    public AsyncRelayCommand PrintCommand { get; }

    /// <summary>Перечитывает доступные заявки.</summary>
    private async Task LoadAsync()
    {
        var items = await facade.GetRequestsAsync(SearchText, SelectedStatus);
        Selected = null;
        Items.Clear();
        foreach (var item in items)
            Items.Add(item);
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(IsEmpty));
        StatusMessage = $"Загружено заявок: {items.Count}.";
    }
}

/// <summary>Каталог устройств для приёмщика.</summary>
public sealed class DevicesViewModel : ScreenViewModel
{
    private string search = "";
    private Device? selected;
    private readonly IWorkflowFacade facade;
    /// <summary>Создаёт каталог.</summary><param name = "facade">Операции.</param><param name = "dialogs">Окна.</param><param name = "logger">Журнал.</param>
    public DevicesViewModel(IWorkflowFacade facade, IWorkspaceDialogs dialogs, IErrorLogger logger) : base(logger)
    {
        this.facade = facade;
        LoadCommand = Command(LoadAsync);
        NewCommand = Command(async () =>
        {
            if (await dialogs.EditDeviceAsync(null))
                await LoadAsync();
        });
        EditCommand = Command(async () =>
        {
            if (Selected != null && await dialogs.EditDeviceAsync(Selected))
                await LoadAsync();
        }, () => Selected != null);
    }

    public ObservableCollection<Device> Items { get; } = new();
    public string SearchText { get => search; set => SetProperty(ref search, value); }
    public Device? Selected { get => selected; set => SetProperty(ref selected, value); }
    public string CountText => $"Устройств: {Items.Count}";
    public AsyncRelayCommand LoadCommand { get; }
    public AsyncRelayCommand NewCommand { get; }
    public AsyncRelayCommand EditCommand { get; }

    /// <summary>Перечитывает каталог.</summary>
    private async Task LoadAsync()
    {
        var items = await facade.GetDevicesAsync(SearchText);
        Selected = null;
        Items.Clear();
        foreach (var x in items)
            Items.Add(x);
        OnPropertyChanged(nameof(CountText));
        StatusMessage = CountText;
    }
}

/// <summary>Управление сотрудниками администратором.</summary>
public sealed class EmployeesViewModel : ScreenViewModel
{
    private readonly IAuthService auth;
    private Employee? selected;
    /// <summary>Создаёт раздел сотрудников.</summary><param name = "auth">Авторизация.</param><param name = "dialogs">Окна.</param><param name = "logger">Журнал.</param>
    public EmployeesViewModel(IAuthService auth, IWorkspaceDialogs dialogs, IErrorLogger logger) : base(logger)
    {
        this.auth = auth;
        LoadCommand = Command(LoadAsync);
        NewCommand = Command(async () =>
        {
            if (await dialogs.EditEmployeeAsync(null))
                await LoadAsync();
        });
        EditCommand = Command(async () =>
        {
            if (Selected != null && await dialogs.EditEmployeeAsync(Selected))
                await LoadAsync();
        }, () => Selected != null);
    }

    public ObservableCollection<Employee> Items { get; } = new();
    public Employee? Selected { get => selected; set => SetProperty(ref selected, value); }
    public AsyncRelayCommand LoadCommand { get; }
    public AsyncRelayCommand NewCommand { get; }
    public AsyncRelayCommand EditCommand { get; }

    /// <summary>Загружает текущие учётные записи.</summary>
    private async Task LoadAsync()
    {
        var items = await auth.GetEmployeesAsync();
        Selected = null;
        Items.Clear();
        foreach (var e in items)
            Items.Add(e);
        StatusMessage = $"Сотрудников: {items.Count}. Отключение сохраняет историю заявок.";
    }
}

/// <summary>Обзор доступных пользователю заявок.</summary>
public sealed class OverviewViewModel : ScreenViewModel
{
    private int open, newCount, ready, total;
    private RepairRequest? selected;
    private readonly IWorkflowFacade facade;
    /// <summary>Создаёт рабочий стол.</summary><param name = "facade">Операции.</param><param name = "dialogs">Окна.</param><param name = "session">Сессия.</param><param name = "logger">Журнал.</param>
    public OverviewViewModel(IWorkflowFacade facade, IWorkspaceDialogs dialogs, UserSession session, IErrorLogger logger) : base(logger)
    {
        this.facade = facade;
        CanCreate = session.Current != null && WorkflowRules.IsCoordinator(session.Current.Role);
        LoadCommand = Command(LoadAsync);
        OpenCommand = Command(async () =>
        {
            if (Selected != null)
            {
                await dialogs.EditRequestAsync(Selected.Id);
                await LoadAsync();
            }
        }, () => Selected != null);
    }

    public bool CanCreate { get; }
    public ObservableCollection<RepairRequest> Recent { get; } = new();
    public int OpenCount { get => open; private set => SetProperty(ref open, value); }
    public int NewCount { get => newCount; private set => SetProperty(ref newCount, value); }
    public int ReadyCount { get => ready; private set => SetProperty(ref ready, value); }
    public int TotalCount { get => total; private set => SetProperty(ref total, value); }
    public RepairRequest? Selected { get => selected; set => SetProperty(ref selected, value); }
    public bool NoRequests => Recent.Count == 0;
    public AsyncRelayCommand LoadCommand { get; }
    public AsyncRelayCommand OpenCommand { get; }

    /// <summary>Вычисляет показатели только из доступных заявок.</summary>
    private async Task LoadAsync()
    {
        var items = await facade.GetRequestsAsync("");
        TotalCount = items.Count;
        OpenCount = items.Count(x => x.Status is not (RepairStatus.Closed or RepairStatus.Cancelled));
        NewCount = items.Count(x => x.Status is RepairStatus.New or RepairStatus.Submitted);
        ReadyCount = items.Count(x => x.Status == RepairStatus.Ready);
        Selected = null;
        Recent.Clear();
        foreach (var x in items.Take(6))
            Recent.Add(x);
        OnPropertyChanged(nameof(NoRequests));
        StatusMessage = "Рабочий стол обновлён.";
    }
}

/// <summary>Отчёт за период создания заявок с выгрузкой CSV.</summary>
public sealed class ReportsViewModel : ScreenViewModel
{
    private DateTime? from = DateTime.Today.AddDays(-30), to = DateTime.Today;
    private readonly IWorkflowFacade facade;
    private int total, closed;
    private decimal amount;
    /// <summary>Создаёт отчёт.</summary><param name = "facade">Операции.</param><param name = "dialogs">Экспорт.</param><param name = "logger">Журнал.</param>
    public ReportsViewModel(IWorkflowFacade facade, IWorkspaceDialogs dialogs, IErrorLogger logger) : base(logger)
    {
        this.facade = facade;
        LoadCommand = Command(LoadAsync);
        ExportCommand = Command(() => dialogs.ExportRequestsAsync(Items.ToArray()), () => Items.Count > 0);
    }

    public DateTime? FromDate { get => from; set => SetProperty(ref from, value); }
    public DateTime? ToDate { get => to; set => SetProperty(ref to, value); }
    public ObservableCollection<RepairRequest> Items { get; } = new();
    public ObservableCollection<StatusTotal> StatusTotals { get; } = new();
    public int Total { get => total; private set => SetProperty(ref total, value); }
    public int Closed { get => closed; private set => SetProperty(ref closed, value); }
    public decimal Amount { get => amount; private set => SetProperty(ref amount, value); }
    public AsyncRelayCommand LoadCommand { get; }
    public AsyncRelayCommand ExportCommand { get; }

    /// <summary>Отбирает заявки по локальной дате приёма; сумма не называется выручкой.</summary>
    private async Task LoadAsync()
    {
        if (!FromDate.HasValue || !ToDate.HasValue || FromDate.Value.Date > ToDate.Value.Date)
            throw new ArgumentException("Укажите корректный период: начало не позже окончания.");
        var list = (await facade.GetRequestsAsync("")).Where(x => x.CreatedAt.Date >= FromDate.Value.Date && x.CreatedAt.Date <= ToDate.Value.Date).ToArray();
        Items.Clear();
        foreach (var x in list)
            Items.Add(x);
        Total = list.Length;
        Closed = list.Count(x => x.Status == RepairStatus.Closed);
        Amount = list.Where(x => x.Status == RepairStatus.Closed).Sum(x => x.FinalCost ?? 0);
        StatusTotals.Clear();
        foreach (var status in Enum.GetValues<RepairStatus>())
            StatusTotals.Add(new(Labels.Status(status), list.Count(x => x.Status == status)));
        StatusMessage = $"Отчёт сформирован. Заявок за период создания: {Total}.";
    }
}

/// <summary>Строка группировки отчёта.</summary>
public sealed record StatusTotal(string Status, int Count);
