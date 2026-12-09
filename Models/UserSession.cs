namespace ServiceCenterApp.Models;
/// <summary>Сессия сотрудника только в памяти текущего запуска.</summary>
public sealed class UserSession
{
    public AuthenticatedUser? Current { get; private set; }

    public event EventHandler? SignedOut;
    /// <summary>Устанавливает сессию после проверки пароля.</summary><param name = "user">Проверенный сотрудник.</param>
    public void Start(AuthenticatedUser user) => Current = user;
    /// <summary>Удаляет сведения о вошедшем сотруднике.</summary>
    public void End()
    {
        Current = null;
        SignedOut?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Сессия стала недействительной после изменения учётной записи.</summary>
public sealed class SessionExpiredException : UnauthorizedAccessException
{
    /// <summary>Создаёт понятное сообщение.</summary>
    public SessionExpiredException() : base("Сеанс завершён. Войдите в приложение заново.")
    {
    }
}
