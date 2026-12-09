using ServiceCenterApp.Models;

namespace ServiceCenterApp.Services;
/// <summary>Сохранение настроек интерфейса отдельно для каждого сотрудника.</summary>
public interface IWorkspaceStateStore
{
    /// <summary>Читает параметры или возвращает значения по умолчанию.</summary><param name = "userId">Сотрудник.</param>
    WorkspaceState Load(int userId);
    /// <summary>Сохраняет параметры без учётных секретов.</summary><param name = "userId">Сотрудник.</param><param name = "state">Параметры.</param>
    void Save(int userId, WorkspaceState state);
}
