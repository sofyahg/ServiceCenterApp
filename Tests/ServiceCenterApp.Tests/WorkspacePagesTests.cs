using ServiceCenterApp.Models;
using ServiceCenterApp.Services;
using ServiceCenterApp.ViewModels;
using Xunit;

namespace ServiceCenterApp.Tests;
/// <summary>Проверяет действующие страницы и редакторы полного приложения.</summary>
public sealed class WorkspacePagesTests
{
    [Fact]
    public async Task CustomerSendsOnlySubmittedRequest()
    {
        var f = new Fixture(UserRole.Customer);
        var vm = new RequestEditorViewModel(f.Facade, f.Session, null, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        Assert.Equal(RepairStatus.Submitted, vm.Status);
        Assert.True(vm.CanChooseDevice);
        Assert.False(vm.CanChangeIntake);
        Assert.Single(vm.StatusOptions);
        vm.DeviceId = 1;
        vm.Problem = "Искрит двигатель дрели";
        await vm.SaveCommand.ExecuteAsync();
        Assert.True(vm.WasSaved);
        Assert.Null(f.Facade.LastSaved!.MasterId);
        Assert.Null(f.Facade.LastSaved.EstimatedCost);
    }

    [Fact]
    public async Task CustomerCanCancelSubmittedButCannotEditRepairFields()
    {
        var f = new Fixture(UserRole.Customer);
        f.Facade.Items[0] = f.Facade.Items[0] with
        {
            Status = RepairStatus.Submitted
        };
        var vm = new RequestEditorViewModel(f.Facade, f.Session, 1, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        Assert.False(vm.CanEdit);
        Assert.False(vm.CanChangeIntake);
        Assert.True(vm.CanCancel);
        await vm.CancelRequestCommand.ExecuteAsync();
        Assert.True(vm.WasSaved);
        Assert.Equal(RepairStatus.Cancelled, f.Facade.LastSaved!.Status);
    }

    [Fact]
    public async Task EmptyDeviceListExplainsNextStepsAndBlocksSave()
    {
        var f = new Fixture();
        f.Facade.NoDevices = true;
        var vm = new RequestEditorViewModel(f.Facade, f.Session, null, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        Assert.True(vm.NeedsDevice);
        Assert.False(vm.HasDevices);
        Assert.False(vm.SaveCommand.CanExecute(null));
        Assert.Contains("Клиенты", vm.StatusMessage);
        Assert.Contains("Инструменты", vm.StatusMessage);
    }

    [Fact]
    public async Task RequestRequiresDeviceAndProblemAndDoesNotDuplicateChoices()
    {
        var f = new Fixture();
        var vm = new RequestEditorViewModel(f.Facade, f.Session, null, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        await vm.LoadCommand.ExecuteAsync();
        Assert.Single(vm.Devices);
        Assert.False(vm.NeedsDevice);
        Assert.False(vm.SaveCommand.CanExecute(null));
        vm.DeviceId = 1;
        vm.Problem = "Не включается";
        Assert.True(vm.SaveCommand.CanExecute(null));
        await vm.SaveCommand.ExecuteAsync();
        Assert.True(vm.WasSaved);
    }

    /// <summary>Обзор рассчитывает показатели по возвращённым службой заявкам.</summary>
    [Fact]
    public async Task OverviewCalculatesRealStatusCounts()
    {
        var f = new Fixture();
        var vm = new OverviewViewModel(f.Facade, f.Dialogs, f.Session, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        Assert.Equal(2, vm.OpenCount);
        Assert.Equal(1, vm.NewCount);
        Assert.Equal(1, vm.ReadyCount);
        Assert.Equal(3, vm.TotalCount);
    }

    /// <summary>При сбое обновления старые сведения не уничтожаются.</summary>
    [Fact]
    public async Task OverviewPreservesDataOnError()
    {
        var f = new Fixture();
        var vm = new OverviewViewModel(f.Facade, f.Dialogs, f.Session, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        f.Facade.FailLoad = true;
        await vm.LoadCommand.ExecuteAsync();
        Assert.True(vm.IsError);
        Assert.Equal(3, vm.Recent.Count);
        Assert.False(vm.IsBusy);
    }

    /// <summary>Отчёт учитывает только выбранные локальные даты приёма.</summary>
    [Fact]
    public async Task ReportFiltersIntakeDate()
    {
        var f = new Fixture();
        var vm = new ReportsViewModel(f.Facade, f.Dialogs, f.Logger)
        {
            FromDate = DateTime.Today,
            ToDate = DateTime.Today
        };
        await vm.LoadCommand.ExecuteAsync();
        Assert.Equal(2, vm.Total);
    }

    /// <summary>Стоимость готового, но не выданного ремонта не попадает в сумму выданных.</summary>
    [Fact]
    public async Task ReportSumsOnlyIssuedRequests()
    {
        var f = new Fixture();
        var vm = new ReportsViewModel(f.Facade, f.Dialogs, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        Assert.Equal(1, vm.Closed);
        Assert.Equal(500, vm.Amount);
        Assert.Equal(3, vm.StatusTotals.Sum(x => x.Count));
    }

    /// <summary>Неправильный период даёт понятную ошибку.</summary>
    [Fact]
    public async Task ReportRejectsReversedDates()
    {
        var f = new Fixture();
        var vm = new ReportsViewModel(f.Facade, f.Dialogs, f.Logger)
        {
            FromDate = DateTime.Today,
            ToDate = DateTime.Today.AddDays(-1)
        };
        await vm.LoadCommand.ExecuteAsync();
        Assert.True(vm.IsError);
        Assert.Empty(vm.Items);
    }

    /// <summary>Выгружаются только строки сформированного отчёта.</summary>
    [Fact]
    public async Task ReportExportsCurrentFilteredRows()
    {
        var f = new Fixture();
        var vm = new ReportsViewModel(f.Facade, f.Dialogs, f.Logger)
        {
            FromDate = DateTime.Today,
            ToDate = DateTime.Today
        };
        await vm.LoadCommand.ExecuteAsync();
        await vm.ExportCommand.ExecuteAsync();
        Assert.Equal(2, f.Dialogs.Exported.Count);
    }

    /// <summary>Новая заявка начинается с одного допустимого состояния.</summary>
    [Fact]
    public async Task NewRequestOffersOnlyNewStatus()
    {
        var f = new Fixture();
        var vm = new RequestEditorViewModel(f.Facade, f.Session, null, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        Assert.Single(vm.StatusOptions);
        Assert.Equal(RepairStatus.New, vm.Status);
        Assert.True(vm.CanChooseDevice);
    }

    /// <summary>Мастер не загружает общий каталог и не видит отмену среди действий.</summary>
    [Fact]
    public async Task MasterEditorHasOnlyRepairFields()
    {
        var f = new Fixture(UserRole.Master);
        var vm = new RequestEditorViewModel(f.Facade, f.Session, 1, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        Assert.False(vm.CanChangeIntake);
        Assert.False(vm.CanChooseDevice);
        Assert.True(vm.CanEdit);
        Assert.DoesNotContain(vm.StatusOptions, x => x.Value == RepairStatus.Cancelled);
        Assert.Equal(0, f.Facade.DeviceLoads);
    }

    /// <summary>Мастер просматривает готовое устройство без возможности выдать его.</summary>
    [Fact]
    public async Task MasterReadyRequestIsReadOnly()
    {
        var f = new Fixture(UserRole.Master);
        var vm = new RequestEditorViewModel(f.Facade, f.Session, 2, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        Assert.False(vm.CanEdit);
        Assert.False(vm.SaveCommand.CanExecute(null));
        await vm.SaveCommand.ExecuteAsync();
        Assert.Null(f.Facade.LastSaved);
    }

    /// <summary>Приёмщик может выдать готовую заявку.</summary>
    [Fact]
    public async Task ReceptionistCanChooseIssueTransition()
    {
        var f = new Fixture(UserRole.Receptionist);
        var vm = new RequestEditorViewModel(f.Facade, f.Session, 2, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        Assert.True(vm.CanEdit);
        Assert.Contains(vm.StatusOptions, x => x.Value == RepairStatus.Closed);
    }

    /// <summary>Выданная заявка неизменяема даже для администратора.</summary>
    [Fact]
    public async Task ClosedEditorIsReadOnly()
    {
        var f = new Fixture();
        var vm = new RequestEditorViewModel(f.Facade, f.Session, 3, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        Assert.False(vm.CanEdit);
        Assert.False(vm.SaveCommand.CanExecute(null));
    }

    /// <summary>Суммы редактора преобразуются и передаются в службу.</summary>
    [Fact]
    public async Task RequestEditorSavesParsedValuesAndCloses()
    {
        var f = new Fixture();
        var vm = new RequestEditorViewModel(f.Facade, f.Session, null, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        vm.DeviceId = 1;
        vm.Problem = "Не включается";
        vm.EstimatedCost = "1200,50";
        await vm.SaveCommand.ExecuteAsync();
        Assert.True(vm.WasSaved);
        Assert.Equal(1200.50m, f.Facade.LastSaved?.EstimatedCost);
    }

    /// <summary>Ошибочная стоимость сохраняет ввод и не закрывает редактор.</summary>
    [Fact]
    public async Task InvalidCostKeepsEditorOpen()
    {
        var f = new Fixture();
        var vm = new RequestEditorViewModel(f.Facade, f.Session, null, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        vm.DeviceId = 1;
        vm.Problem = "Тест";
        vm.FinalCost = "не число";
        await vm.SaveCommand.ExecuteAsync();
        Assert.True(vm.IsError);
        Assert.False(vm.WasSaved);
        Assert.Equal("Тест", vm.Problem);
    }

    /// <summary>Исходное устройство открывается без признака изменений.</summary>
    [Fact]
    public async Task DeviceEditorInitiallyMatchesStoredCard()
    {
        var f = new Fixture();
        var vm = new DeviceEditorViewModel(f.Facade, new Clients(), Fixture.Device, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        Assert.False(vm.IsDirty);
        Assert.Equal("Модель", vm.Model);
    }

    /// <summary>Изменения устройства помечаются и сохраняются.</summary>
    [Fact]
    public async Task DeviceEditorSavesChanges()
    {
        var f = new Fixture();
        var vm = new DeviceEditorViewModel(f.Facade, new Clients(), Fixture.Device, f.Logger);
        await vm.LoadCommand.ExecuteAsync();
        vm.Model = "Новая модель";
        Assert.True(vm.IsDirty);
        await vm.SaveCommand.ExecuteAsync();
        Assert.True(vm.WasSaved);
    }

    private sealed class Fixture
    {
        public static readonly Device Device = new(1, 1, "Клиент", "12345", "Ноутбук", "Марка", "Модель", "Серия", "Вид", "Комплект", [1]);
        public UserSession Session { get; } = new();
        public Logger Logger { get; } = new();
        public Dialogs Dialogs { get; } = new();
        public Facade Facade { get; }

        public Fixture(UserRole role = UserRole.Administrator)
        {
            Session.Start(new(2, "test", "Тест", role, Guid.NewGuid()));
            Facade = new(Session);
        }
    }

    private sealed class Logger : IErrorLogger
    {
        public void Log(Exception exception)
        {
        }
    }

    private sealed class Clients : IClientService
    {
        public Task<IReadOnlyList<Client>> GetClientsAsync(string search) => Task.FromResult<IReadOnlyList<Client>>([new(1, "Клиент", "12345")]);
        public Task<Client> SaveClientAsync(Client client) => Task.FromResult(client);
    }

    private sealed class Facade : IWorkflowFacade
    {
        private readonly UserSession session;
        public List<RepairRequest> Items { get; } = new();
        public bool FailLoad { get; set; }
        public bool NoDevices { get; set; }
        public int DeviceLoads { get; private set; }
        public RequestEdit? LastSaved { get; private set; }

        public Facade(UserSession session)
        {
            this.session = session;
            foreach (var pair in new[]
            {
                (1, RepairStatus.New),
                (2, RepairStatus.Ready),
                (3, RepairStatus.Closed)
            }

            )
                Items.Add(new(pair.Item1, 1, 2, 2, "Клиент", "12345", "Ноутбук", "", "Мастер", pair.Item2, "Тест", "Диагностика", "Ремонт", 100, 500, DateTime.Today.AddDays(pair.Item1 == 3 ? -2 : 0).ToUniversalTime(), null, [1]));
        }

        public Task<IReadOnlyList<Device>> GetDevicesAsync(string search)
        {
            DeviceLoads++;
            return Task.FromResult<IReadOnlyList<Device>>(NoDevices ? [] : [Fixture.Device]);
        }

        public Task<int> SaveDeviceAsync(DeviceEdit edit) => Task.FromResult(1);
        public Task<IReadOnlyList<Employee>> GetMastersAsync() => Task.FromResult<IReadOnlyList<Employee>>([new(2, "master", "Мастер", UserRole.Master, true)]);
        public Task<IReadOnlyList<RepairRequest>> GetRequestsAsync(string search, RepairStatus? status = null)
        {
            if (FailLoad)
                throw new InvalidOperationException("Тестовая ошибка");
            return Task.FromResult<IReadOnlyList<RepairRequest>>(Items);
        }

        public Task<RepairRequest> GetRequestAsync(int id) => Task.FromResult(Items.Single(x => x.Id == id));
        public Task<int> SaveRequestAsync(RequestEdit edit)
        {
            WorkflowRules.ValidateRequest(session.Current!, edit.Id == 0 ? null : Items.Single(x => x.Id == edit.Id), edit);
            LastSaved = edit;
            return Task.FromResult(edit.Id == 0 ? 4 : edit.Id);
        }

        public Task<IReadOnlyList<RequestHistoryItem>> GetHistoryAsync(int requestId) => Task.FromResult<IReadOnlyList<RequestHistoryItem>>([]);
    }

    private sealed class Dialogs : IWorkspaceDialogs
    {
        public IReadOnlyList<RepairRequest> Exported { get; private set; } = [];

        public Task<bool> EditDeviceAsync(Device? device) => Task.FromResult(false);
        public Task<bool> EditRequestAsync(int? requestId) => Task.FromResult(false);
        public Task<bool> EditEmployeeAsync(Employee? employee) => Task.FromResult(false);
        public Task ShowHistoryAsync(int requestId) => Task.CompletedTask;
        public Task PrintRequestAsync(int requestId) => Task.CompletedTask;
        public Task ChangePasswordAsync() => Task.CompletedTask;
        public Task ExportRequestsAsync(IReadOnlyList<RepairRequest> requests)
        {
            Exported = requests;
            return Task.CompletedTask;
        }

        public void ShowHelp()
        {
        }
    }
}
