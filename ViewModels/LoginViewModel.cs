using ServiceCenterApp.Infrastructure;
using ServiceCenterApp.Services;
using ServiceCenterApp.Models;

namespace ServiceCenterApp.ViewModels;
/// <summary>Обычный вход и первоначальное создание администратора.</summary>
public sealed class LoginViewModel : ScreenViewModel
{
    private readonly IAuthService auth;
    private bool setup, ready, registration;
    private string phone = "";
    private string login = "", name = "", password = "", repeat = "";
    /// <summary>Связывает команды входа.</summary><param name = "auth">Авторизация.</param><param name = "logger">Журнал.</param>
    public LoginViewModel(IAuthService auth, IErrorLogger logger) : base(logger)
    {
        this.auth = auth;
        InitializeCommand = Command(async () =>
        {
            IsSetupMode = await auth.NeedsSetupAsync();
            IsReady = true;
            StatusMessage = IsSetupMode ? "Задайте собственные данные первого администратора." : "Войдите или создайте личный кабинет клиента.";
        });
        SubmitCommand = Command(SubmitAsync, () => IsReady);
        ToggleRegistrationCommand = ActionCommand(() =>
        {
            registration = !registration;
            Password = RepeatPassword = "";
            ClearPasswords?.Invoke();
            IsError = false;
            StatusMessage = registration ? "Регистрация создаёт только кабинет клиента. Роли сотрудников выдаёт администратор." : "Введите логин и пароль.";
            NotifyMode();
        }, () => IsReady && !IsSetupMode);
    }

    public AsyncRelayCommand InitializeCommand { get; }
    public AsyncRelayCommand SubmitCommand { get; }
    public RelayCommand ToggleRegistrationCommand { get; }
    public string Phone { get => phone; set => SetProperty(ref phone, value); }
    public bool IsRegistration => registration && !IsSetupMode;
    public bool IsCreatingAccount => IsSetupMode || IsRegistration;
    public bool CanRegister => IsReady && !IsSetupMode;
    public string SwitchLabel => IsRegistration ? "Уже есть кабинет? Войти" : "Я клиент — создать кабинет";

    private void NotifyMode()
    {
        foreach (var property in new[]
        {
            nameof(IsRegistration),
            nameof(IsCreatingAccount),
            nameof(CanRegister),
            nameof(SwitchLabel),
            nameof(Title),
            nameof(SubmitLabel),
            nameof(Description)
        }

        )
            OnPropertyChanged(property);
    }

    public string Login { get => login; set => SetProperty(ref login, value); }
    public string DisplayName { get => name; set => SetProperty(ref name, value); }
    public string Password { get => password; set => SetProperty(ref password, value); }
    public string RepeatPassword { get => repeat; set => SetProperty(ref repeat, value); }

    public bool IsReady
    {
        get => ready;
        private set
        {
            SetProperty(ref ready, value);
            OnPropertyChanged(nameof(CanRegister));
        }
    }

    public bool IsSetupMode
    {
        get => setup;
        private set
        {
            SetProperty(ref setup, value);
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(SubmitLabel));
            OnPropertyChanged(nameof(Description));
            NotifyMode();
        }
    }

    public string Title => IsSetupMode ? "Первый запуск" : IsRegistration ? "Личный кабинет клиента" : "Рады видеть вас снова";
    public string SubmitLabel => IsSetupMode ? "Создать администратора" : IsRegistration ? "Зарегистрироваться" : "Войти";
    public string Description => IsSetupMode ? "Настройте сервис. Затем добавьте приёмщиков и мастеров." : IsRegistration ? "Добавляйте свой инструмент, отправляйте обращения и следите за ремонтом." : "Ремонт инструментов: от первого обращения до выдачи.";
    public bool IsAuthenticated { get; private set; }

    public event Action? Authenticated;
    public event Action? ClearPasswords;
    /// <summary>Выполняет вход и удаляет пароль из состояния формы после попытки.</summary>
    private async Task SubmitAsync()
    {
        if (IsCreatingAccount)
        {
            string error = PasswordHasher.GetLoginValidationError(Login);
            if (error.Length > 0)
            {
                ShowValidationError(error);
                return;
            }

            if (string.IsNullOrWhiteSpace(DisplayName) || DisplayName.Trim().Length > 150)
            {
                ShowValidationError("Укажите имя и фамилию: от 1 до 150 символов.");
                return;
            }

            error = PasswordHasher.GetValidationError(Password);
            if (error.Length > 0)
            {
                ShowValidationError(error);
                return;
            }

            if (Password != RepeatPassword)
            {
                ShowValidationError("Пароли не совпадают.");
                return;
            }

            if (IsRegistration && ClientValidator.PhoneError(Phone)is string phoneError && phoneError.Length > 0)
            {
                ShowValidationError(phoneError);
                return;
            }
        }
        else if (string.IsNullOrWhiteSpace(Login) || string.IsNullOrEmpty(Password))
        {
            ShowValidationError("Введите логин и пароль.");
            return;
        }

        try
        {
            if (IsSetupMode)
            {
                await auth.CreateFirstAdminAsync(Login, DisplayName, Password);
            }
            else if (IsRegistration)
                await auth.RegisterCustomerAsync(Login, DisplayName, Phone, Password);
            else
                await auth.LoginAsync(Login, Password);
            IsAuthenticated = true;
            Authenticated?.Invoke();
        }
        finally
        {
            Password = "";
            RepeatPassword = "";
            ClearPasswords?.Invoke();
        }
    }
}
