using ServiceCenterApp.Models;

namespace ServiceCenterApp.Services;
/// <summary>Окна редактирования и вывода без зависимости ViewModel от WPF.</summary>
public interface IWorkspaceDialogs
{
    /// <summary>Открывает карточку устройства.</summary><param name = "device">Карточка или null для новой.</param>
    Task<bool> EditDeviceAsync(Device? device);
    /// <summary>Открывает заявку.</summary><param name = "requestId">Номер или null для новой.</param>
    Task<bool> EditRequestAsync(int? requestId);
    /// <summary>Открывает сотрудника.</summary><param name = "employee">Карточка или null для новой.</param>
    Task<bool> EditEmployeeAsync(Employee? employee);
    /// <summary>Показывает историю.</summary><param name = "requestId">Номер заявки.</param>
    Task ShowHistoryAsync(int requestId);
    /// <summary>Открывает квитанцию для просмотра и печати.</summary><param name = "requestId">Номер.</param>
    Task PrintRequestAsync(int requestId);
    /// <summary>Открывает смену собственного пароля.</summary>
    Task ChangePasswordAsync();
    /// <summary>Предлагает пользователю сохранить локальный CSV.</summary><param name = "requests">Доступные строки.</param>
    Task ExportRequestsAsync(IReadOnlyList<RepairRequest> requests);
    /// <summary>Показывает инструкцию по работе.</summary>
    void ShowHelp();
}
