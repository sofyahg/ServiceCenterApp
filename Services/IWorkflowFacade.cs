using ServiceCenterApp.Models;

namespace ServiceCenterApp.Services;
/// <summary>Фасад операций сервисного центра.</summary>
public interface IWorkflowFacade
{
    /// <summary>Читает устройства.</summary><param name = "search">Поиск.</param>
    Task<IReadOnlyList<Device>> GetDevicesAsync(string search);
    /// <summary>Сохраняет устройство.</summary><param name = "edit">Карточка.</param>
    Task<int> SaveDeviceAsync(DeviceEdit edit);
    /// <summary>Читает активных мастеров.</summary>
    Task<IReadOnlyList<Employee>> GetMastersAsync();
    /// <summary>Читает доступные заявки.</summary><param name = "search">Поиск.</param><param name = "status">Фильтр.</param>
    Task<IReadOnlyList<RepairRequest>> GetRequestsAsync(string search, RepairStatus? status = null);
    /// <summary>Читает одну заявку.</summary><param name = "id">Номер.</param>
    Task<RepairRequest> GetRequestAsync(int id);
    /// <summary>Сохраняет заявку и аудит одной транзакцией.</summary><param name = "edit">Изменения.</param>
    Task<int> SaveRequestAsync(RequestEdit edit);
    /// <summary>Читает историю доступной заявки.</summary><param name = "requestId">Номер.</param>
    Task<IReadOnlyList<RequestHistoryItem>> GetHistoryAsync(int requestId);
}
