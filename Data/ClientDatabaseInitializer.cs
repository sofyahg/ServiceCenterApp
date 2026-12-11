using System.IO;
using System.Text.RegularExpressions;

namespace ServiceCenterApp.Data;
/// <summary>Расширяет собственную схему приложения без удаления пользовательских таблиц.</summary>
public sealed class ClientDatabaseInitializer
{
    public const string DatabaseName = "ServiceCenterAppDb";
    private readonly string catalog;
    private readonly Func<string> getServer;
    private readonly SemaphoreSlim gate = new(1, 1);
    private string? initializedServer;
    /// <summary>Создаёт инициализатор; имя тестовой базы можно задать отдельно.</summary><param name = "getServer">Получение сервера.</param><param name = "catalog">Имя собственной базы.</param>
    public ClientDatabaseInitializer(Func<string>? getServer = null, string catalog = DatabaseName)
    {
        if (!Regex.IsMatch(catalog, "^[A-Za-z][A-Za-z0-9_]{0,100}$"))
            throw new ArgumentException("Недопустимое имя базы.");
        this.catalog = catalog;
        this.getServer = getServer ?? ServerConfiguration.LoadServer;
    }

    /// <summary>Создаёт базу и выполняет идемпотентную миграцию.</summary>
    public async Task EnsureReadyAsync()
    {
        string server = getServer();
        await gate.WaitAsync();
        try
        {
            if (initializedServer == server)
                return;
            // Имя проверено регулярным выражением, данные пользователей в DDL не подставляются.
            await new Database(server, "master").ExecuteAsync($"IF DB_ID(N'{catalog}') IS NULL CREATE DATABASE [{catalog}];");
            string sql = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Data", "Migrations", "002_FullApplication.sql"));
            await new Database(server, catalog).ExecuteAsync(sql);
            string portalSql = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Data", "Migrations", "003_CustomerPortal.sql"));
            await new Database(server, catalog).ExecuteAsync(portalSql);
            string intakeSql = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Data", "Migrations", "004_ReceivedAt.sql"));
            await new Database(server, catalog).ExecuteAsync(intakeSql);
            initializedServer = server;
        }
        finally
        {
            gate.Release();
        }
    }
}
