using ServiceCenterApp.Models;

namespace ServiceCenterApp.Services;
/// <summary>Закрывает устаревшую сессию после изменения учётной записи.</summary>
public sealed class SessionErrorLogger : IErrorLogger
{
    private readonly IErrorLogger inner;
    private readonly UserSession session;
    /// <summary>Создаёт журнал с реакцией на истечение сессии.</summary><param name = "inner">Файловый журнал.</param><param name = "session">Сессия.</param>
    public SessionErrorLogger(IErrorLogger inner, UserSession session)
    {
        this.inner = inner;
        this.session = session;
    }

    /// <summary>Записывает ошибку и завершает недействительный сеанс.</summary><param name = "exception">Ошибка.</param>
    public void Log(Exception exception)
    {
        inner.Log(exception);
        if (exception is SessionExpiredException && session.Current != null)
            session.End();
    }
}
