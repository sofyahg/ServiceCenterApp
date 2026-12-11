using System.Data;
using Microsoft.Data.SqlClient;
using ServiceCenterApp.Data;
using ServiceCenterApp.Models;

namespace ServiceCenterApp.Services;
/// <summary>Проверяет пароли и хранит только соль и медленный хеш.</summary>
public sealed class SqlAuthService : IAuthService
{
    private readonly Func<Database> createDatabase;
    private readonly Func<Task> initialize;
    private readonly AuthorizationGate authorization;
    private readonly UserSession session;
    private static readonly PasswordDigest Dummy = new(new byte[32], new byte[32], PasswordHasher.DefaultIterations);
    /// <summary>Атомарная регистрация: новая карточка владельца и кабинет. Совпадение телефона не даёт доступ к чужим ремонтам.</summary>
    public async Task<AuthenticatedUser> RegisterCustomerAsync(string login, string name, string phone, string password)
    {
        login = PasswordHasher.NormalizeLogin(login);
        var client = ClientValidator.Normalize(new(0, name, phone));
        var digest = await PasswordHasher.HashAsync(password);
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        using var configured = new SqlCommand("SELECT COUNT(*) FROM service_center.Users WITH(UPDLOCK,HOLDLOCK) WHERE Role=N'Administrator' AND IsActive=1", c, tx);
        if (Convert.ToInt32(await configured.ExecuteScalarAsync()) == 0)
            throw new ArgumentException("Сначала сотрудник сервиса должен выполнить первоначальную настройку.");
        using var exists = new SqlCommand("SELECT COUNT(*) FROM service_center.Users WITH(UPDLOCK,HOLDLOCK) WHERE Login=@login", c, tx);
        exists.Parameters.AddWithValue("@login", login);
        if (Convert.ToInt32(await exists.ExecuteScalarAsync()) != 0)
            throw new ArgumentException("Этот логин уже занят. Выберите другой.");
        using var addClient = new SqlCommand("INSERT service_center.Clients(FullName,Phone) OUTPUT INSERTED.Id VALUES(@name,@phone)", c, tx);
        addClient.Parameters.AddWithValue("@name", client.FullName);
        addClient.Parameters.AddWithValue("@phone", client.Phone);
        int clientId = Convert.ToInt32(await addClient.ExecuteScalarAsync());
        using var addUser = new SqlCommand("INSERT service_center.Users(Login,DisplayName,PasswordHash,PasswordSalt,PasswordIterations,Role,ClientId) OUTPUT INSERTED.Id,INSERTED.SecurityStamp VALUES(@login,@name,@hash,@salt,@iterations,N'Customer',@client)", c, tx);
        SetCredentials(addUser, login, client.FullName, digest);
        addUser.Parameters.AddWithValue("@client", clientId);
        AuthenticatedUser user;
        using (var r = await addUser.ExecuteReaderAsync())
        {
            await r.ReadAsync();
            user = new(r.GetInt32(0), login, client.FullName, UserRole.Customer, r.GetGuid(1), clientId);
        }

        tx.Commit();
        session.Start(user);
        return user;
    }

    /// <summary>Создаёт службу авторизации.</summary><param name = "createDatabase">База.</param><param name = "initialize">Миграция.</param><param name = "authorization">Проверка прав.</param><param name = "session">Сессия.</param>
    public SqlAuthService(Func<Database> createDatabase, Func<Task> initialize, AuthorizationGate authorization, UserSession session)
    {
        this.createDatabase = createDatabase;
        this.initialize = initialize;
        this.authorization = authorization;
        this.session = session;
    }

    /// <summary>Определяет необходимость создания самого первого администратора.</summary>
    public async Task<bool> NeedsSetupAsync()
    {
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        using var cmd = new SqlCommand("SELECT COUNT(*) FROM service_center.Users", c);
        return Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 0;
    }

    /// <summary>Создаёт единственного начального администратора без общего пароля.</summary><param name = "login">Логин.</param><param name = "name">Имя.</param><param name = "password">Пароль пользователя.</param>
    public async Task<AuthenticatedUser> CreateFirstAdminAsync(string login, string name, string password)
    {
        login = PasswordHasher.NormalizeLogin(login);
        name = WorkflowRules.Required(name, "Ф. И. О.", 150);
        var digest = await PasswordHasher.HashAsync(password);
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        using var check = new SqlCommand("SELECT COUNT(*) FROM service_center.Users WITH(UPDLOCK,HOLDLOCK)", c, tx);
        if (Convert.ToInt32(await check.ExecuteScalarAsync()) != 0)
            throw new ArgumentException("Администратор уже создан. Используйте обычный вход.");
        using var insert = new SqlCommand("INSERT service_center.Users(Login,DisplayName,PasswordHash,PasswordSalt,PasswordIterations,Role) OUTPUT INSERTED.Id,INSERTED.SecurityStamp VALUES(@login,@name,@hash,@salt,@iterations,N'Administrator')", c, tx);
        SetCredentials(insert, login, name, digest);
        int id;
        Guid stamp;
        using (var reader = await insert.ExecuteReaderAsync())
        {
            await reader.ReadAsync();
            id = reader.GetInt32(0);
            stamp = reader.GetGuid(1);
        }

        tx.Commit();
        var user = new AuthenticatedUser(id, login, name, UserRole.Administrator, stamp);
        session.Start(user);
        return user;
    }

    /// <summary>Проверяет вход и ограничивает повторные попытки.</summary><param name = "login">Логин.</param><param name = "password">Пароль.</param>
    public async Task<AuthenticatedUser> LoginAsync(string login, string password)
    {
        login = login.Trim().ToLowerInvariant();
        if (login.Length > 60 || password.Length > 128)
            throw new ArgumentException("Неверный логин или пароль. При повторных ошибках подождите 5 минут.");
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        using var tx = c.BeginTransaction();
        using var get = new SqlCommand("SELECT Id,DisplayName,Role,IsActive,SecurityStamp,PasswordHash,PasswordSalt,PasswordIterations,FailedAttempts,LockedUntilUtc,ClientId FROM service_center.Users WITH(UPDLOCK,ROWLOCK) WHERE Login=@login", c, tx);
        get.Parameters.Add("@login", SqlDbType.NVarChar, 60).Value = login;
        int id = 0, attempts = 0;
        int? clientId = null;
        string name = "";
        UserRole role = default;
        bool active = false;
        Guid stamp = default;
        DateTime? locked = null;
        PasswordDigest digest = Dummy;
        using (var r = await get.ExecuteReaderAsync())
            if (await r.ReadAsync())
            {
                id = r.GetInt32(0);
                name = r.GetString(1);
                role = Enum.Parse<UserRole>(r.GetString(2));
                active = r.GetBoolean(3);
                stamp = r.GetGuid(4);
                digest = new((byte[])r[5], (byte[])r[6], r.GetInt32(7));
                attempts = r.GetInt32(8);
                locked = r.IsDBNull(9) ? null : r.GetDateTime(9);
                clientId = r.IsDBNull(10) ? null : r.GetInt32(10);
            }

        bool matches = await Task.Run(() => PasswordHasher.Verify(password, digest));
        bool blocked = locked.HasValue && locked.Value > DateTime.UtcNow;
        if (id == 0 || !active || !matches || blocked)
        {
            if (id > 0 && !blocked)
            {
                if (locked.HasValue && locked.Value <= DateTime.UtcNow)
                    attempts = 0;
                attempts++;
                using var fail = new SqlCommand("UPDATE service_center.Users SET FailedAttempts=@attempts,LockedUntilUtc=CASE WHEN @attempts>=5 THEN DATEADD(minute,5,SYSUTCDATETIME()) ELSE NULL END WHERE Id=@id", c, tx);
                fail.Parameters.AddWithValue("@attempts", attempts);
                fail.Parameters.AddWithValue("@id", id);
                await fail.ExecuteNonQueryAsync();
            }

            tx.Commit();
            throw new ArgumentException("Неверный логин или пароль. При повторных ошибках подождите 5 минут.");
        }

        using var reset = new SqlCommand("UPDATE service_center.Users SET FailedAttempts=0,LockedUntilUtc=NULL WHERE Id=@id", c, tx);
        reset.Parameters.AddWithValue("@id", id);
        await reset.ExecuteNonQueryAsync();
        tx.Commit();
        var user = new AuthenticatedUser(id, login, name, role, stamp, clientId);
        session.Start(user);
        return user;
    }

    /// <summary>Возвращает сотрудников только администратору.</summary>
    public async Task<IReadOnlyList<Employee>> GetEmployeesAsync()
    {
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        await authorization.RequireAsync(c, null, UserRole.Administrator);
        using var cmd = new SqlCommand("SELECT Id,Login,DisplayName,Role,IsActive FROM service_center.Users WHERE Role<>N'Customer' ORDER BY DisplayName", c);
        using var r = await cmd.ExecuteReaderAsync();
        var items = new List<Employee>();
        while (await r.ReadAsync())
            items.Add(new(r.GetInt32(0), r.GetString(1), r.GetString(2), Enum.Parse<UserRole>(r.GetString(3)), r.GetBoolean(4)));
        return items;
    }

    /// <summary>Создаёт сотрудника, меняет роль или сбрасывает пароль с аннулированием старой сессии.</summary><param name = "edit">Параметры.</param>
    public async Task SaveEmployeeAsync(EmployeeEdit edit)
    {
        string login = PasswordHasher.NormalizeLogin(edit.Login), name = WorkflowRules.Required(edit.DisplayName, "Ф. И. О.", 150);
        if (!Enum.IsDefined(edit.Role) || edit.Role == UserRole.Customer)
            throw new ArgumentException("Выберите роль.");
        PasswordDigest? digest = null;
        if (edit.Id == 0 || edit.NewPassword.Length > 0)
            digest = await PasswordHasher.HashAsync(edit.NewPassword);
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        using var tx = c.BeginTransaction(IsolationLevel.Serializable);
        var user = await authorization.RequireAsync(c, tx, UserRole.Administrator);
        if (edit.Id > 0)
        {
            using var customer = new SqlCommand("SELECT COUNT(*) FROM service_center.Users WHERE Id=@id AND Role=N'Customer'", c, tx);
            customer.Parameters.AddWithValue("@id", edit.Id);
            if (Convert.ToInt32(await customer.ExecuteScalarAsync()) > 0)
                throw new UnauthorizedAccessException("Клиента нельзя превратить в сотрудника или изменить через карточку сотрудника.");
        }

        if (edit.Id == user.Id && (!edit.IsActive || edit.Role != UserRole.Administrator || edit.NewPassword.Length > 0))
            throw new ArgumentException("Свою роль и активность менять нельзя. Для своего пароля используйте «Сменить пароль».");
        if (edit.Id > 0 && (!edit.IsActive || edit.Role != UserRole.Master))
        {
            using var assigned = new SqlCommand("SELECT COUNT(*) FROM service_center.Requests WHERE MasterId=@id AND Status NOT IN(N'Closed',N'Cancelled')", c, tx);
            assigned.Parameters.AddWithValue("@id", edit.Id);
            if (Convert.ToInt32(await assigned.ExecuteScalarAsync()) > 0)
                throw new ArgumentException("Сначала переназначьте открытые заявки этого мастера.");
        }

        if (edit.Id > 0 && (!edit.IsActive || edit.Role != UserRole.Administrator))
        {
            using var last = new SqlCommand("SELECT COUNT(*) FROM service_center.Users WITH(UPDLOCK,HOLDLOCK) WHERE Role=N'Administrator' AND IsActive=1 AND Id<>@id", c, tx);
            last.Parameters.AddWithValue("@id", edit.Id);
            if (Convert.ToInt32(await last.ExecuteScalarAsync()) == 0)
                throw new ArgumentException("Нельзя отключить последнего администратора.");
        }

        string sql = edit.Id == 0 ? "INSERT service_center.Users(Login,DisplayName,Role,IsActive,PasswordHash,PasswordSalt,PasswordIterations) VALUES(@login,@name,@role,@active,@hash,@salt,@iterations)" : "UPDATE service_center.Users SET Login=@login,DisplayName=@name,Role=@role,IsActive=@active,SecurityStamp=CASE WHEN Role<>@role OR IsActive<>@active OR @hasPassword=1 THEN NEWID() ELSE SecurityStamp END" + (digest != null ? ",PasswordHash=@hash,PasswordSalt=@salt,PasswordIterations=@iterations,FailedAttempts=0,LockedUntilUtc=NULL" : "") + " WHERE Id=@id";
        using var cmd = new SqlCommand(sql, c, tx);
        cmd.Parameters.AddWithValue("@id", edit.Id);
        cmd.Parameters.AddWithValue("@role", edit.Role.ToString());
        cmd.Parameters.AddWithValue("@active", edit.IsActive);
        cmd.Parameters.AddWithValue("@hasPassword", digest != null);
        SetCredentials(cmd, login, name, digest);
        try
        {
            if (await cmd.ExecuteNonQueryAsync() == 0)
                throw new ArgumentException("Сотрудник не найден.");
        }
        catch (SqlException ex)when (ex.Number is 2601 or 2627)
        {
            throw new ArgumentException("Этот логин уже занят.");
        }

        tx.Commit();
    }

    /// <summary>Меняет собственный пароль после проверки старого.</summary><param name = "oldPassword">Старый пароль.</param><param name = "newPassword">Новый.</param>
    public async Task ChangePasswordAsync(string oldPassword, string newPassword)
    {
        var digest = await PasswordHasher.HashAsync(newPassword);
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        using var tx = c.BeginTransaction();
        var user = await authorization.RequireAsync(c, tx);
        using var get = new SqlCommand("SELECT PasswordHash,PasswordSalt,PasswordIterations FROM service_center.Users WITH(UPDLOCK) WHERE Id=@id", c, tx);
        get.Parameters.AddWithValue("@id", user.Id);
        PasswordDigest old;
        using (var r = await get.ExecuteReaderAsync())
        {
            await r.ReadAsync();
            old = new((byte[])r[0], (byte[])r[1], r.GetInt32(2));
        }

        if (!await Task.Run(() => PasswordHasher.Verify(oldPassword, old)))
            throw new ArgumentException("Текущий пароль введён неверно.");
        using var save = new SqlCommand("UPDATE service_center.Users SET PasswordHash=@hash,PasswordSalt=@salt,PasswordIterations=@iterations,SecurityStamp=NEWID(),FailedAttempts=0,LockedUntilUtc=NULL OUTPUT INSERTED.SecurityStamp WHERE Id=@id", c, tx);
        SetCredentials(save, user.Login, user.DisplayName, digest);
        save.Parameters.AddWithValue("@id", user.Id);
        Guid stamp = (Guid)(await save.ExecuteScalarAsync())!;
        tx.Commit();
        session.Start(user with { SecurityStamp = stamp });
    }

    /// <summary>Добавляет параметры учётной записи без подстановки строк в SQL.</summary><param name = "cmd">Команда.</param><param name = "login">Логин.</param><param name = "name">Имя.</param><param name = "digest">Хеш или null.</param>
    private static void SetCredentials(SqlCommand cmd, string login, string name, PasswordDigest? digest)
    {
        cmd.Parameters.Add("@login", SqlDbType.NVarChar, 60).Value = login;
        cmd.Parameters.Add("@name", SqlDbType.NVarChar, 150).Value = name;
        if (digest == null)
            return;
        cmd.Parameters.Add("@hash", SqlDbType.VarBinary, 32).Value = digest.Hash;
        cmd.Parameters.Add("@salt", SqlDbType.VarBinary, 32).Value = digest.Salt;
        cmd.Parameters.Add("@iterations", SqlDbType.Int).Value = digest.Iterations;
    }
}
