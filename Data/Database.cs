using System.Data;
using Microsoft.Data.SqlClient;

namespace ServiceCenterApp.Data;
/// <summary>Выполняет параметризованные запросы SQL Server.</summary>
public sealed class Database
{
    private readonly string connectionString;
    /// <summary>Создаёт доступ к указанной базе.</summary><param name = "server">Имя SQL Server.</param><param name = "catalog">База.</param>
    public Database(string server, string catalog = ClientDatabaseInitializer.DatabaseName)
    {
        connectionString = new SqlConnectionStringBuilder
        {
            DataSource = server,
            InitialCatalog = catalog,
            IntegratedSecurity = true,
            Encrypt = true,
            TrustServerCertificate = true,
            ConnectTimeout = 8
        }.ConnectionString;
    }

    /// <summary>Открывает соединение.</summary>
    public async Task<SqlConnection> OpenAsync()
    {
        var c = new SqlConnection(connectionString);
        try
        {
            await c.OpenAsync();
            return c;
        }
        catch
        {
            await c.DisposeAsync();
            throw;
        }
    }

    /// <summary>Добавляет параметры с явно заданными типами.</summary><param name = "cmd">Команда.</param><param name = "values">Имена и значения.</param>
    public static void Parameters(SqlCommand cmd, params (string Name, object? Value)[] values)
    {
        foreach (var(name, value)in values)
        {
            var p = value switch
            {
                int => new SqlParameter(name, SqlDbType.Int),
                decimal => new SqlParameter(name, SqlDbType.Decimal)
                {
                    Precision = 12,
                    Scale = 2
                },
                _ => new SqlParameter(name, SqlDbType.NVarChar, -1)};
            p.Value = value ?? DBNull.Value;
            cmd.Parameters.Add(p);
        }
    }

    /// <summary>Читает таблицу.</summary><param name = "sql">Запрос.</param><param name = "values">Параметры.</param>
    public async Task<DataTable> QueryAsync(string sql, params (string Name, object? Value)[] values)
    {
        await using var c = await OpenAsync();
        using var cmd = new SqlCommand(sql, c);
        Parameters(cmd, values);
        using var reader = await cmd.ExecuteReaderAsync();
        var table = new DataTable();
        table.Load(reader);
        return table;
    }

    /// <summary>Выполняет изменение.</summary><param name = "sql">Запрос.</param><param name = "values">Параметры.</param>
    public async Task ExecuteAsync(string sql, params (string Name, object? Value)[] values)
    {
        await using var c = await OpenAsync();
        using var cmd = new SqlCommand(sql, c);
        Parameters(cmd, values);
        await cmd.ExecuteNonQueryAsync();
    }
}
