namespace ServiceCenterApp.Services;
/// <summary>Запись технических ошибок без вывода деталей SQL пользователю.</summary>
public interface IErrorLogger
{
    /// <summary>Записывает исключение.</summary><param name = "exception">Ошибка.</param>
    void Log(Exception exception);
}
