using System.IO;

namespace ServiceCenterApp.Data;
/// <summary>Читает уже существующую настройку SQL Server из Server.txt.</summary>
public static class ServerConfiguration
{
    /// <summary>Возвращает имя сервера; вызывается заново при повторной загрузке.</summary>
    public static string LoadServer()
    {
        string file = Path.Combine(AppContext.BaseDirectory, "Server.txt");
        if (!File.Exists(file))
            throw new ArgumentException("Рядом с программой отсутствует Server.txt. Укажите в нём имя сервера из SSMS.");
        string server = File.ReadAllText(file).Trim();
        if (string.IsNullOrWhiteSpace(server))
            throw new ArgumentException("Файл Server.txt пуст. Укажите имя вашего SQL Server.");
        return server;
    }
}
