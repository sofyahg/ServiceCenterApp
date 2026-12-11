using ServiceCenterApp.Models;

namespace ServiceCenterApp.Services;
/// <summary>Вход, первоначальная настройка и управление сотрудниками.</summary>
public interface IAuthService
{
    /// <summary>Создаёт личный кабинет только с ролью клиента; роль не принимается из формы.</summary>
    Task<AuthenticatedUser> RegisterCustomerAsync(string login, string name, string phone, string password);
    /// <summary>Проверяет, требуется ли первоначальная настройка.</summary>
    Task<bool> NeedsSetupAsync();
    /// <summary>Создаёт первого администратора.</summary><param name = "login">Логин.</param><param name = "name">Имя.</param><param name = "password">Заданный пользователем пароль.</param>
    Task<AuthenticatedUser> CreateFirstAdminAsync(string login, string name, string password);
    /// <summary>Проверяет пароль и открывает сессию.</summary><param name = "login">Логин.</param><param name = "password">Пароль.</param>
    Task<AuthenticatedUser> LoginAsync(string login, string password);
    /// <summary>Читает сотрудников для администратора.</summary>
    Task<IReadOnlyList<Employee>> GetEmployeesAsync();
    /// <summary>Сохраняет сотрудника с проверкой прав.</summary><param name = "edit">Карточка.</param>
    Task SaveEmployeeAsync(EmployeeEdit edit);
    /// <summary>Меняет собственный пароль.</summary><param name = "oldPassword">Текущий пароль.</param><param name = "newPassword">Новый пароль.</param>
    Task ChangePasswordAsync(string oldPassword, string newPassword);
}
