namespace ServiceCenterApp.Models;
/// <summary>Параметры рабочего места без паролей и сохранения авторизации.</summary>
public sealed record WorkspaceState(double Width = 1260, double Height = 770, bool Maximized = false, string Page = "Home", string ClientSearch = "", string DeviceSearch = "", string RequestSearch = "", RepairStatus? RequestStatus = null);
