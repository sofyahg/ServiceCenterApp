using ServiceCenterApp.Models;
using ServiceCenterApp.Services;
using ServiceCenterApp.ViewModels;
using Xunit;

namespace ServiceCenterApp.Tests;
/// <summary>Проверяет доступность разделов и восстановление состояния с учётом роли.</summary>
public sealed class WorkspaceRoleTests
{
    [Fact]
    public async Task CustomerHasOwnCabinetWithoutEmployeeSections()
    {
        var f = new Fixture(UserRole.Customer, new WorkspaceState(Page: "Reports"));
        Assert.True(f.Vm.CanCreate);
        Assert.True(f.Vm.DevicesCommand.CanExecute(null));
        Assert.True(f.Vm.NewRequestCommand.CanExecute(null));
        Assert.False(f.Vm.ClientsCommand.CanExecute(null));
        Assert.False(f.Vm.EmployeesCommand.CanExecute(null));
        Assert.False(f.Vm.ReportsCommand.CanExecute(null));
        await f.Vm.InitializeCommand.ExecuteAsync();
        Assert.True(f.Vm.IsHome);
        Assert.Equal("Мои заявки", f.Vm.RequestNavLabel);
    }

    /// <summary>Мастер не получает команды приёмщика и администратора.</summary>
    [Fact]
    public async Task MasterCannotOpenRestrictedSectionsOrCreateRequest()
    {
        var f = new Fixture(UserRole.Master);
        Assert.False(f.Vm.CanManage);
        Assert.False(f.Vm.IsAdmin);
        Assert.False(f.Vm.ClientsCommand.CanExecute(null));
        Assert.False(f.Vm.DevicesCommand.CanExecute(null));
        Assert.False(f.Vm.EmployeesCommand.CanExecute(null));
        Assert.False(f.Vm.NewRequestCommand.CanExecute(null));
        Assert.True(f.Vm.RequestsCommand.CanExecute(null));
        await f.Vm.NewRequestCommand.ExecuteAsync();
        Assert.Equal(0, f.Dialogs.CreatedRequests);
    }

    /// <summary>Приёмщик ведёт каталоги, но не сотрудников.</summary>
    [Fact]
    public void ReceptionistCanManageIntakeButNotEmployees()
    {
        var f = new Fixture(UserRole.Receptionist);
        Assert.True(f.Vm.CanManage);
        Assert.True(f.Vm.NewRequestCommand.CanExecute(null));
        Assert.False(f.Vm.EmployeesCommand.CanExecute(null));
    }

    /// <summary>Администратор управляет сотрудниками.</summary>
    [Fact]
    public void AdministratorCanManageEmployees() => Assert.True(new Fixture(UserRole.Administrator).Vm.EmployeesCommand.CanExecute(null));
    /// <summary>Старые настройки не открывают мастеру запрещённую страницу.</summary>
    [Fact]
    public async Task RestoringPreferencesCannotBypassRole()
    {
        var f = new Fixture(UserRole.Master, new WorkspaceState(Page: "Employees"));
        await f.Vm.InitializeCommand.ExecuteAsync();
        Assert.True(f.Vm.IsHome);
    }

    /// <summary>Поиск и доступный раздел восстанавливаются.</summary>
    [Fact]
    public async Task RequestFilterAndPageAreRestored()
    {
        var f = new Fixture(UserRole.Master, new WorkspaceState(Page: "Requests", RequestSearch: "123", RequestStatus: RepairStatus.Repair));
        await f.Vm.InitializeCommand.ExecuteAsync();
        Assert.True(f.Vm.IsRequests);
        Assert.Equal("123", f.Vm.Requests.SearchText);
        Assert.Equal(RepairStatus.Repair, f.Vm.Requests.SelectedStatus);
    }

    /// <summary>Сохраняются настройки текущего сотрудника без пароля.</summary>
    [Fact]
    public void WindowSettingsAreStoredForCurrentEmployee()
    {
        var f = new Fixture(UserRole.Administrator);
        f.Vm.SaveUiState(1200, 750, true);
        Assert.Equal(10, f.Store.SavedUserId);
        Assert.True(f.Store.Value.Maximized);
        Assert.Equal(1200, f.Store.Value.Width);
    }

    /// <summary>Набор подменённых зависимостей без SQL.</summary>
    private sealed class Fixture
    {
        public WorkspaceViewModel Vm { get; }
        public Dialogs Dialogs { get; } = new();
        public Store Store { get; }

        /// <summary>Создаёт рабочее пространство указанной роли.</summary><param name = "role">Роль.</param><param name = "state">Настройки.</param>
        public Fixture(UserRole role, WorkspaceState? state = null)
        {
            Store = new Store
            {
                Value = state ?? new()
            };
            var session = new UserSession();
            session.Start(new(10, "test", "Тест", role, Guid.NewGuid()));
            var logger = new Logger();
            var interaction = new Interaction();
            Vm = new(new ClientsViewModel(new Clients(), interaction, logger), new Facade(), new Auth(), Dialogs, session, interaction, logger, Store);
        }
    }

    private sealed class Logger : IErrorLogger
    {
        public void Log(Exception exception)
        {
        }
    }

    private sealed class Interaction : IUserInteraction
    {
        public bool ConfirmDiscardChanges() => true;
        public void ShowAbout()
        {
        }
    }

    private sealed class Store : IWorkspaceStateStore
    {
        public WorkspaceState Value { get; set; } = new();
        public int SavedUserId { get; private set; }

        public WorkspaceState Load(int userId) => Value;
        public void Save(int userId, WorkspaceState state)
        {
            SavedUserId = userId;
            Value = state;
        }
    }

    private sealed class Clients : IClientService
    {
        public Task<IReadOnlyList<Client>> GetClientsAsync(string search) => Task.FromResult<IReadOnlyList<Client>>([]);
        public Task<Client> SaveClientAsync(Client client) => Task.FromResult(client);
    }

    private sealed class Facade : IWorkflowFacade
    {
        public Task<IReadOnlyList<Device>> GetDevicesAsync(string search) => Task.FromResult<IReadOnlyList<Device>>([]);
        public Task<int> SaveDeviceAsync(DeviceEdit edit) => throw new NotSupportedException();
        public Task<IReadOnlyList<Employee>> GetMastersAsync() => Task.FromResult<IReadOnlyList<Employee>>([]);
        public Task<IReadOnlyList<RepairRequest>> GetRequestsAsync(string search, RepairStatus? status = null) => Task.FromResult<IReadOnlyList<RepairRequest>>([]);
        public Task<RepairRequest> GetRequestAsync(int id) => throw new NotSupportedException();
        public Task<int> SaveRequestAsync(RequestEdit edit) => throw new NotSupportedException();
        public Task<IReadOnlyList<RequestHistoryItem>> GetHistoryAsync(int requestId) => Task.FromResult<IReadOnlyList<RequestHistoryItem>>([]);
    }

    private sealed class Auth : IAuthService
    {
        public Task<AuthenticatedUser> RegisterCustomerAsync(string login, string name, string phone, string password) => throw new NotSupportedException();
        public Task<bool> NeedsSetupAsync() => Task.FromResult(false);
        public Task<AuthenticatedUser> CreateFirstAdminAsync(string login, string name, string password) => throw new NotSupportedException();
        public Task<AuthenticatedUser> LoginAsync(string login, string password) => throw new NotSupportedException();
        public Task<IReadOnlyList<Employee>> GetEmployeesAsync() => Task.FromResult<IReadOnlyList<Employee>>([]);
        public Task SaveEmployeeAsync(EmployeeEdit edit) => Task.CompletedTask;
        public Task ChangePasswordAsync(string oldPassword, string newPassword) => Task.CompletedTask;
    }

    private sealed class Dialogs : IWorkspaceDialogs
    {
        public int CreatedRequests { get; private set; }

        public Task<bool> EditDeviceAsync(Device? device) => Task.FromResult(false);
        public Task<bool> EditRequestAsync(int? requestId)
        {
            CreatedRequests++;
            return Task.FromResult(false);
        }

        public Task<bool> EditEmployeeAsync(Employee? employee) => Task.FromResult(false);
        public Task ShowHistoryAsync(int requestId) => Task.CompletedTask;
        public Task PrintRequestAsync(int requestId) => Task.CompletedTask;
        public Task ChangePasswordAsync() => Task.CompletedTask;
        public Task ExportRequestsAsync(IReadOnlyList<RepairRequest> requests) => Task.CompletedTask;
        public void ShowHelp()
        {
        }
    }
}
