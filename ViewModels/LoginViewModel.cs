using ServiceCenterApp.Infrastructure;
using ServiceCenterApp.Services;

namespace ServiceCenterApp.ViewModels;
/// <summary>Обычный вход и первоначальное создание администратора.</summary>
public sealed class LoginViewModel : ScreenViewModel
{
    private readonly IAuthService auth;
    private bool setup, ready;
    private string login = "", name = "", password = "", repeat = "";
    /// <summary>Связывает команды входа.</summary><param name = "auth">Авторизация.</param><param name = "logger">Журнал.</param>
    public LoginViewModel(IAuthService auth, IErrorLogger logger) : base(logger)
    {
        this.auth = auth;
        InitializeCommand = Command(async () =>
        {
            IsSetupMode = await auth.NeedsSetupAsync();
            IsReady = true;
            StatusMessage = IsSetupMode ? "Задайте собственные данные первого администратора." : "Введите данные, выданные администратором.";
        });
        SubmitCommand = Command(SubmitAsync, () => IsReady);
    }

    public AsyncRelayCommand InitializeCommand { get; }
    public AsyncRelayCommand SubmitCommand { get; }
    public string Login { get => login; set => SetProperty(ref login, value); }
    public string DisplayName { get => name; set => SetProperty(ref name, value); }
    public string Password { get => password; set => SetProperty(ref password, value); }
    public string RepeatPassword { get => repeat; set => SetProperty(ref repeat, value); }
    public bool IsReady { get => ready; private set => SetProperty(ref ready, value); }

    public bool IsSetupMode
    {
        get => setup;
        private set
        {
            SetProperty(ref setup, value);
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(SubmitLabel));
            OnPropertyChanged(nameof(Description));
        }
    }

    public string Title => IsSetupMode ? "Первый запуск" : "Вход в сервисный центр";
    public string SubmitLabel => IsSetupMode ? "Создать администратора" : "Войти";
    public string Description => IsSetupMode ? "Создайте администратора. Затем он добавит приёмщиков и мастеров." : "Ваши заявки, клиенты и ремонты — в одном рабочем пространстве.";
    public bool IsAuthenticated { get; private set; }

    public event Action? Authenticated;
    public event Action? ClearPasswords;
    /// <summary>Выполняет вход и удаляет пароль из состояния формы после попытки.</summary>
    private async Task SubmitAsync()
    {
        try
        {
            if (IsSetupMode)
            {
                if (Password != RepeatPassword)
                    throw new ArgumentException("Пароли не совпадают.");
                await auth.CreateFirstAdminAsync(Login, DisplayName, Password);
            }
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
