using ServiceCenterApp.Infrastructure;
using ServiceCenterApp.Models;
using ServiceCenterApp.Services;

namespace ServiceCenterApp.ViewModels;
/// <summary>Карточка сотрудника; общий пароль не используется.</summary>
public sealed class EmployeeEditorViewModel : EditorViewModel
{
    private readonly Employee? original;
    private string login = "", name = "", password = "";
    private UserRole role = UserRole.Receptionist;
    private bool active = true;
    /// <summary>Создаёт форму администратора.</summary><param name = "auth">Сотрудники.</param><param name = "original">Карточка.</param><param name = "logger">Журнал.</param>
    public EmployeeEditorViewModel(IAuthService auth, Employee? original, IErrorLogger logger) : base(logger)
    {
        this.original = original;
        if (original != null)
        {
            login = original.Login;
            name = original.DisplayName;
            role = original.Role;
            active = original.IsActive;
        }

        SaveCommand = Command(async () =>
        {
            string error = PasswordHasher.GetLoginValidationError(Login);
            if (error.Length > 0)
            {
                ShowValidationError(error);
                return;
            }

            if (string.IsNullOrWhiteSpace(DisplayName) || DisplayName.Trim().Length > 150)
            {
                ShowValidationError("Укажите Ф. И. О. сотрудника: от 1 до 150 символов.");
                return;
            }

            if (original == null || NewPassword.Length > 0)
            {
                error = PasswordHasher.GetValidationError(NewPassword);
                if (error.Length > 0)
                {
                    ShowValidationError(error);
                    return;
                }
            }

            await auth.SaveEmployeeAsync(new(original?.Id ?? 0, Login, DisplayName, Role, IsActive, NewPassword));
            NewPassword = "";
            Finish();
        });
    }

    public string Title => original == null ? "Новый сотрудник" : $"Сотрудник № {original.Id}";
    public Choice<UserRole>[] Roles => Labels.Roles;
    public AsyncRelayCommand SaveCommand { get; }
    public string Login { get => login; set => SetProperty(ref login, value); }
    public string DisplayName { get => name; set => SetProperty(ref name, value); }
    public UserRole Role { get => role; set => SetProperty(ref role, value); }
    public bool IsActive { get => active; set => SetProperty(ref active, value); }
    public string NewPassword { get => password; set => SetProperty(ref password, value); }
    public string PasswordHint => original == null ? "Задайте пароль: от 10 символов, буква и цифра." : "Оставьте пустым, чтобы сохранить пароль. Новый пароль завершит старые сеансы сотрудника.";
    public override bool IsDirty => original == null ? Login != "" || DisplayName != "" || NewPassword != "" : Login != original.Login || DisplayName != original.DisplayName || Role != original.Role || IsActive != original.IsActive || NewPassword != "";
}

/// <summary>Смена пароля текущего сотрудника с проверкой старого.</summary>
public sealed class PasswordViewModel : EditorViewModel
{
    private string old = "", password = "", repeat = "";
    /// <summary>Создаёт редактор собственного пароля.</summary><param name = "auth">Авторизация.</param><param name = "logger">Журнал.</param>
    public PasswordViewModel(IAuthService auth, IErrorLogger logger) : base(logger)
    {
        SaveCommand = Command(async () =>
        {
            if (string.IsNullOrEmpty(OldPassword))
            {
                ShowValidationError("Введите текущий пароль.");
                return;
            }

            string error = PasswordHasher.GetValidationError(NewPassword);
            if (error.Length > 0)
            {
                ShowValidationError(error);
                return;
            }

            if (NewPassword != RepeatPassword)
            {
                ShowValidationError("Новые пароли не совпадают.");
                return;
            }

            await auth.ChangePasswordAsync(OldPassword, NewPassword);
            old = password = repeat = "";
            Finish();
        });
    }

    public string OldPassword { get => old; set => SetProperty(ref old, value); }
    public string NewPassword { get => password; set => SetProperty(ref password, value); }
    public string RepeatPassword { get => repeat; set => SetProperty(ref repeat, value); }
    public AsyncRelayCommand SaveCommand { get; }
    public override bool IsDirty => old != "" || password != "" || repeat != "";
}
