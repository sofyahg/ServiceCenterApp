using ServiceCenterApp.Models;
using ServiceCenterApp.Services;
using ServiceCenterApp.ViewModels;
using Xunit;

namespace ServiceCenterApp.Tests;
/// <summary>Обычные ошибки ввода не создают исключений и не запускают хеширование в службе.</summary>
public sealed class PasswordFormValidationTests
{
    [Fact]
    public async Task RegistrationValidatesPhoneAndRegistersCustomer()
    {
        var auth = new SpyAuth
        {
            Setup = false
        };
        var vm = new LoginViewModel(auth, new SpyLogger());
        await vm.InitializeCommand.ExecuteAsync();
        Assert.True(vm.CanRegister);
        vm.ToggleRegistrationCommand.Execute(null);
        Assert.True(vm.IsRegistration);
        vm.Login = "customer";
        vm.DisplayName = "Тестовый клиент";
        vm.Password = vm.RepeatPassword = "CustomerPassword123";
        vm.Phone = "не телефон";
        await vm.SubmitCommand.ExecuteAsync();
        Assert.True(vm.IsError);
        Assert.Equal(0, auth.Calls);
        vm.Phone = "1234567890";
        await vm.SubmitCommand.ExecuteAsync();
        Assert.True(vm.IsAuthenticated);
        Assert.Equal(1, auth.Registrations);
        Assert.Equal("", vm.Password);
    }

    /// <summary>Слабый пароль при первом запуске остаётся обычной ошибкой формы.</summary><param name = "password">Учебный пример неверного ввода.</param>
    [Theory]
    [InlineData("")]
    [InlineData("short1")]
    [InlineData("onlyletterspassword")]
    [InlineData("123456789012")]
    public async Task SetupShowsPasswordHintWithoutCallingService(string password)
    {
        var auth = new SpyAuth();
        var logger = new SpyLogger();
        var vm = new LoginViewModel(auth, logger);
        await vm.InitializeCommand.ExecuteAsync();
        vm.Login = "test.admin";
        vm.DisplayName = "Тестовый администратор";
        vm.Password = password;
        vm.RepeatPassword = password;
        await vm.SubmitCommand.ExecuteAsync();
        Assert.True(vm.IsError);
        Assert.Contains("10–128", vm.StatusMessage);
        Assert.False(vm.IsBusy);
        Assert.False(vm.IsAuthenticated);
        Assert.Equal(0, auth.Calls);
        Assert.Equal(0, logger.Errors);
        Assert.Equal(password, vm.Password);
    }

    /// <summary>Несовпадение паролей не превращается в исключение.</summary>
    [Fact]
    public async Task SetupMismatchKeepsFormOpen()
    {
        var auth = new SpyAuth();
        var logger = new SpyLogger();
        var vm = new LoginViewModel(auth, logger);
        await vm.InitializeCommand.ExecuteAsync();
        vm.Login = "test.admin";
        vm.DisplayName = "Тест";
        vm.Password = "ExamplePassword123";
        vm.RepeatPassword = "OtherPassword123";
        await vm.SubmitCommand.ExecuteAsync();
        Assert.True(vm.IsError);
        Assert.Contains("не совпадают", vm.StatusMessage);
        Assert.Equal(0, auth.Calls);
        Assert.Equal(0, logger.Errors);
    }

    /// <summary>Корректный ввод по-прежнему передаётся службе.</summary>
    [Fact]
    public async Task ValidSetupAuthenticatesAndClearsPasswords()
    {
        var auth = new SpyAuth();
        var vm = new LoginViewModel(auth, new SpyLogger());
        await vm.InitializeCommand.ExecuteAsync();
        vm.Login = "test.admin";
        vm.DisplayName = "Тест";
        vm.Password = vm.RepeatPassword = "ExamplePassword123";
        await vm.SubmitCommand.ExecuteAsync();
        Assert.Equal(1, auth.Calls);
        Assert.True(vm.IsAuthenticated);
        Assert.Empty(vm.Password);
        Assert.Empty(vm.RepeatPassword);
    }

    /// <summary>Политика нового пароля не применяется к обычному входу.</summary>
    [Fact]
    public async Task RegularLoginDelegatesPasswordCheckToAuthentication()
    {
        var auth = new SpyAuth
        {
            Setup = false
        };
        var vm = new LoginViewModel(auth, new SpyLogger());
        await vm.InitializeCommand.ExecuteAsync();
        vm.Login = "test.admin";
        vm.Password = "old1";
        await vm.SubmitCommand.ExecuteAsync();
        Assert.True(vm.IsAuthenticated);
        Assert.Equal(1, auth.Calls);
    }

    /// <summary>Нового сотрудника нельзя сохранить со слабым паролем.</summary>
    [Fact]
    public async Task EmployeePasswordIsCheckedInForm()
    {
        var auth = new SpyAuth();
        var logger = new SpyLogger();
        var vm = new EmployeeEditorViewModel(auth, null, logger)
        {
            Login = "employee",
            DisplayName = "Тест",
            NewPassword = "short1"
        };
        await vm.SaveCommand.ExecuteAsync();
        Assert.True(vm.IsError);
        Assert.False(vm.WasSaved);
        Assert.Equal(0, auth.Calls);
        Assert.Equal(0, logger.Errors);
    }

    /// <summary>Пустое поле при редактировании сохраняет существующий пароль.</summary>
    [Fact]
    public async Task ExistingEmployeeDoesNotRequirePasswordReset()
    {
        var auth = new SpyAuth();
        var vm = new EmployeeEditorViewModel(auth, new(1, "employee", "Тест", UserRole.Master, true), new SpyLogger());
        await vm.SaveCommand.ExecuteAsync();
        Assert.True(vm.WasSaved);
        Assert.Equal(1, auth.Calls);
    }

    /// <summary>Смена пароля проверяет формат до обращения к службе.</summary>
    [Fact]
    public async Task ChangePasswordShowsHintWithoutServiceCall()
    {
        var auth = new SpyAuth();
        var logger = new SpyLogger();
        var vm = new PasswordViewModel(auth, logger)
        {
            OldPassword = "OldPassword123",
            NewPassword = "short1",
            RepeatPassword = "short1"
        };
        await vm.SaveCommand.ExecuteAsync();
        Assert.True(vm.IsError);
        Assert.False(vm.WasSaved);
        Assert.Equal(0, auth.Calls);
        Assert.Equal(0, logger.Errors);
    }

    /// <summary>Несовпадение повторного пароля показывается в форме.</summary>
    [Fact]
    public async Task ChangePasswordMismatchDoesNotThrow()
    {
        var auth = new SpyAuth();
        var logger = new SpyLogger();
        var vm = new PasswordViewModel(auth, logger)
        {
            OldPassword = "OldPassword123",
            NewPassword = "NewPassword123",
            RepeatPassword = "OtherPassword123"
        };
        await vm.SaveCommand.ExecuteAsync();
        Assert.True(vm.IsError);
        Assert.Contains("не совпадают", vm.StatusMessage);
        Assert.Equal(0, auth.Calls);
        Assert.Equal(0, logger.Errors);
    }

    /// <summary>Проверка формата не выбрасывает исключение даже для отсутствующего ввода.</summary>
    [Fact]
    public void PasswordHintHandlesNull() => Assert.NotEmpty(PasswordHasher.GetValidationError(null));
    /// <summary>Защитная проверка службы выполняется до создания фоновой задачи.</summary>
    [Fact]
    public void HashAsyncRejectsInvalidInputSynchronously()
    {
        Task<PasswordDigest>? task = null;
        Assert.Throws<ArgumentException>(() =>
        {
            task = PasswordHasher.HashAsync("short1");
        });
        Assert.Null(task);
    }

    private sealed class SpyLogger : IErrorLogger
    {
        public int Errors { get; private set; }

        public void Log(Exception exception) => Errors++;
    }

    private sealed class SpyAuth : IAuthService
    {
        public int Registrations { get; private set; }

        public Task<AuthenticatedUser> RegisterCustomerAsync(string login, string name, string phone, string password)
        {
            Calls++;
            Registrations++;
            return Task.FromResult(new AuthenticatedUser(5, login, name, UserRole.Customer, Guid.NewGuid(), 3));
        }

        public int Calls { get; private set; }
        public bool Setup { get; set; } = true;

        private static AuthenticatedUser User() => new(1, "test.admin", "Тест", UserRole.Administrator, Guid.NewGuid());
        public Task<bool> NeedsSetupAsync() => Task.FromResult(Setup);
        public Task<AuthenticatedUser> CreateFirstAdminAsync(string login, string name, string password)
        {
            Calls++;
            return Task.FromResult(User());
        }

        public Task<AuthenticatedUser> LoginAsync(string login, string password)
        {
            Calls++;
            return Task.FromResult(User());
        }

        public Task<IReadOnlyList<Employee>> GetEmployeesAsync() => Task.FromResult<IReadOnlyList<Employee>>([]);
        public Task SaveEmployeeAsync(EmployeeEdit edit)
        {
            Calls++;
            return Task.CompletedTask;
        }

        public Task ChangePasswordAsync(string oldPassword, string newPassword)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }
}
