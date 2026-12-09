using System.IO;

namespace ServiceCenterApp.Services;
/// <summary>Сохраняет диагностические сообщения в пользовательской папке приложения.</summary>
public sealed class FileErrorLogger : IErrorLogger
{
    /// <summary>Записывает ошибку; сбой журнала не прерывает работу интерфейса.</summary>
    /// <param name = "exception">Ошибка.</param>
    public void Log(Exception exception)
    {
        try
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ServiceCenterApp");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "errors.log"), $"{DateTime.Now:O} {exception}{Environment.NewLine}");
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
