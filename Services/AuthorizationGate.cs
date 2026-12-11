using Microsoft.Data.SqlClient;
using ServiceCenterApp.Data;
using ServiceCenterApp.Models;

namespace ServiceCenterApp.Services;
/// <summary>Повторно проверяет сотрудника и его права в SQL Server перед операцией.</summary>
public sealed class AuthorizationGate
{
    private readonly UserSession session;
    /// <summary>Создаёт проверку текущей сессии.</summary><param name = "session">Сессия.</param>
    public AuthorizationGate(UserSession session) => this.session = session;
    /// <summary>Проверяет активность, штамп и роли внутри соединения/транзакции операции.</summary>
    /// <param name = "connection">Соединение.</param><param name = "transaction">Транзакция.</param><param name = "roles">Допустимые роли; пусто — любая.</param>
    public async Task<AuthenticatedUser> RequireAsync(SqlConnection connection, SqlTransaction? transaction = null, params UserRole[] roles)
    {
        var current = session.Current ?? throw new SessionExpiredException();
        using var command = new SqlCommand("SELECT Login,DisplayName,Role,IsActive,SecurityStamp,ClientId FROM service_center.Users WHERE Id=@id", connection, transaction);
        command.Parameters.AddWithValue("@id", current.Id);
        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync() || !reader.GetBoolean(3) || reader.GetGuid(4) != current.SecurityStamp)
            throw new SessionExpiredException();
        var user = new AuthenticatedUser(current.Id, reader.GetString(0), reader.GetString(1), Enum.Parse<UserRole>(reader.GetString(2)), reader.GetGuid(4), reader.IsDBNull(5) ? null : reader.GetInt32(5));
        if (roles.Length > 0 && !roles.Contains(user.Role))
            throw new UnauthorizedAccessException("Ваша роль не разрешает эту операцию.");
        return user;
    }
}
