using System.IO;
using System.Text.Json;
using ServiceCenterApp.Models;

namespace ServiceCenterApp.Services;
/// <summary>Пользовательские настройки в LocalAppData; сбой файла не блокирует программу.</summary>
public sealed class JsonWorkspaceStateStore : IWorkspaceStateStore
{
    /// <summary>Определяет файл настроек.</summary><param name = "id">Сотрудник.</param>
    private static string PathFor(int id) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ServiceCenterApp", $"workspace-{id}.json");
    /// <summary>Читает безопасные параметры интерфейса.</summary><param name = "userId">Сотрудник.</param>
    public WorkspaceState Load(int userId)
    {
        try
        {
            var path = PathFor(userId);
            return File.Exists(path) ? JsonSerializer.Deserialize<WorkspaceState>(File.ReadAllText(path)) ?? new() : new();
        }
        catch (IOException)
        {
            return new();
        }
        catch (UnauthorizedAccessException)
        {
            return new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    /// <summary>Записывает файл без пароля и сессии.</summary><param name = "userId">Сотрудник.</param><param name = "state">Параметры.</param>
    public void Save(int userId, WorkspaceState state)
    {
        try
        {
            var path = PathFor(userId);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(state));
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
