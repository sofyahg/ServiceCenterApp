using System.Data;
using Microsoft.Data.SqlClient;
using ServiceCenterApp.Data;
using ServiceCenterApp.Models;

namespace ServiceCenterApp.Services;

/// <summary>Читает и сохраняет клиентов в существующей базе ServiceCenterCourseDb.</summary>
public sealed class SqlClientService : IClientService
{
    private readonly Func<Database> createDatabase;

    /// <summary>Создаёт службу с фабрикой доступа к базе.</summary>
    /// <param name="createDatabase">Создание доступа с актуальным Server.txt.</param>
    public SqlClientService(Func<Database> createDatabase) => this.createDatabase = createDatabase;

    /// <summary>Читает клиентов без загрузки SQL в код окна.</summary><param name="search">Часть имени или телефона.</param>
    public async Task<IReadOnlyList<Client>> GetClientsAsync(string search)
    {
        await using var connection = await createDatabase().OpenAsync();
        using var command = new SqlCommand("""
            SELECT Id, FullName, Phone FROM dbo.Clients
            WHERE @search=N'' OR CHARINDEX(@search,FullName)>0 OR CHARINDEX(@search,Phone)>0
            ORDER BY FullName,Id;
            """, connection);
        command.Parameters.Add("@search", SqlDbType.NVarChar, 150).Value = search.Trim();
        using var reader = await command.ExecuteReaderAsync();
        var clients = new List<Client>();
        while (await reader.ReadAsync())
            clients.Add(new Client(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
        return clients;
    }

    /// <summary>Сохраняет валидную карточку и возвращает присвоенный номер.</summary>
    /// <param name="client">Карточка клиента; Id=0 означает добавление.</param>
    public async Task<Client> SaveClientAsync(Client client)
    {
        client = ClientValidator.Normalize(client);
        await using var connection = await createDatabase().OpenAsync();
        string sql = client.Id == 0
            ? "INSERT dbo.Clients(FullName,Phone) OUTPUT INSERTED.Id VALUES(@name,@phone);"
            : "UPDATE dbo.Clients SET FullName=@name,Phone=@phone OUTPUT INSERTED.Id WHERE Id=@id;";
        using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@name", SqlDbType.NVarChar, 150).Value = client.FullName;
        command.Parameters.Add("@phone", SqlDbType.NVarChar, 30).Value = client.Phone;
        if (client.Id > 0) command.Parameters.Add("@id", SqlDbType.Int).Value = client.Id;
        object? id = await command.ExecuteScalarAsync();
        if (id is null) throw new ArgumentException("Клиент больше не существует. Обновите список.");
        return client with { Id = Convert.ToInt32(id) };
    }
}
