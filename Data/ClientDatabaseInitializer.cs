using System.Data;
using Microsoft.Data.SqlClient;

namespace ServiceCenterApp.Data;

/// <summary>Создаёт отдельную учебную базу приложения, не изменяя базы других заданий.</summary>
public sealed class ClientDatabaseInitializer
{
    public const string DatabaseName = "ServiceCenterAppDb";
    private readonly SemaphoreSlim gate = new(1, 1);
    private string? initializedServer;

    /// <summary>Готовит таблицу клиентов на текущем сервере из Server.txt.</summary>
    public async Task EnsureReadyAsync()
    {
        string server = ServerConfiguration.LoadServer();
        await gate.WaitAsync();
        try
        {
            if (initializedServer == server) return;
            await new Database(server, "master").ExecuteAsync("""
                IF DB_ID(N'ServiceCenterAppDb') IS NULL
                    CREATE DATABASE ServiceCenterAppDb;
                """);
            var db = new Database(server, DatabaseName);
            await db.ExecuteAsync("""
                IF SCHEMA_ID(N'service_center') IS NULL
                    EXEC(N'CREATE SCHEMA service_center');
                IF OBJECT_ID(N'service_center.Clients', N'U') IS NULL
                BEGIN
                    CREATE TABLE service_center.Clients
                    (
                        Id int IDENTITY(1,1) NOT NULL CONSTRAINT PK_ServiceCenterClients PRIMARY KEY,
                        FullName nvarchar(150) NOT NULL,
                        Phone nvarchar(30) NOT NULL
                    );
                END;
                """);
            // Существующую несовместимую таблицу нельзя молча переделывать или удалять.
            await using var connection = await db.OpenAsync();
            using var command = new SqlCommand("""
                SELECT COUNT(*) FROM sys.columns
                WHERE object_id=OBJECT_ID(N'service_center.Clients') AND
                ((name=N'Id' AND TYPE_NAME(user_type_id)=N'int' AND is_identity=1)
                OR (name=N'FullName' AND TYPE_NAME(user_type_id)=N'nvarchar' AND max_length>=300)
                OR (name=N'Phone' AND TYPE_NAME(user_type_id)=N'nvarchar' AND max_length>=60));
                """, connection);
            if (Convert.ToInt32(await command.ExecuteScalarAsync()) != 3)
            {
                using var inspect = new SqlCommand("SELECT CONCAT(name,':',TYPE_NAME(user_type_id),':',max_length,':',is_identity) FROM sys.columns WHERE object_id=OBJECT_ID(N'service_center.Clients')", connection);
                using var reader = await inspect.ExecuteReaderAsync();
                var details = new List<string>();
                while (await reader.ReadAsync()) details.Add(reader.GetString(0));
                throw new ArgumentException("Таблица Clients в " + connection.Database + " имеет другую структуру: " + string.Join(", ",details) + ". Данные не изменены.");
            }
            initializedServer = server;
        }
        finally { gate.Release(); }
    }
}
