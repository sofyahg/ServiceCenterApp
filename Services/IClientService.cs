using ServiceCenterApp.Models;

namespace ServiceCenterApp.Services;
/// <summary>Операции с клиентами, независимые от окон и конкретного хранилища.</summary>
public interface IClientService
{
    /// <summary>Читает клиентов по части имени или телефона.</summary><param name = "search">Поисковая строка.</param>
    Task<IReadOnlyList<Client>> GetClientsAsync(string search);
    /// <summary>Добавляет или изменяет клиента.</summary><param name = "client">Карточка; Id=0 для новой.</param>
    Task<Client> SaveClientAsync(Client client);
}
