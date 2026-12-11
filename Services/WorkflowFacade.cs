using System.Data;
using Microsoft.Data.SqlClient;
using ServiceCenterApp.Data;
using ServiceCenterApp.Models;

namespace ServiceCenterApp.Services;
/// <summary>Паттерн «Фасад»: объединяет права, состояния, данные и аудит в транзакции.</summary>
public sealed class WorkflowFacade : IWorkflowFacade
{
    private readonly Func<Database> createDatabase;
    private readonly Func<Task> initialize;
    private readonly AuthorizationGate authorization;
    private const string RequestSelect = """
        SELECT r.Id,r.DeviceId,r.MasterId,r.CreatedById,c.FullName,c.Phone,
        CONCAT(d.DeviceType,N' ',d.Manufacturer,N' ',d.Model),d.SerialNumber,COALESCE(u.DisplayName,N'Не назначен'),
        r.Status,r.Problem,r.Diagnosis,r.WorkDescription,r.EstimatedCost,r.FinalCost,r.CreatedAtUtc,r.ClosedAtUtc,r.Version,d.Appearance,d.Equipment,r.ReceivedAtUtc
        FROM service_center.Requests r JOIN service_center.Devices d ON d.Id=r.DeviceId
        JOIN service_center.Clients c ON c.Id=d.ClientId LEFT JOIN service_center.Users u ON u.Id=r.MasterId
        """;
    /// <summary>Связывает службы фасада.</summary><param name = "createDatabase">Доступ к базе.</param><param name = "initialize">Миграция.</param><param name = "authorization">Права.</param>
    public WorkflowFacade(Func<Database> createDatabase, Func<Task> initialize, AuthorizationGate authorization)
    {
        this.createDatabase = createDatabase;
        this.initialize = initialize;
        this.authorization = authorization;
    }

    /// <summary>Читает справочник устройств для приёмщика/администратора.</summary><param name = "search">Поиск.</param>
    public async Task<IReadOnlyList<Device>> GetDevicesAsync(string search)
    {
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        var user = await authorization.RequireAsync(c, null, UserRole.Administrator, UserRole.Receptionist, UserRole.Customer);
        using var cmd = new SqlCommand("SELECT d.Id,d.ClientId,c.FullName,c.Phone,d.DeviceType,d.Manufacturer,d.Model,d.SerialNumber,d.Appearance,d.Equipment,d.Version FROM service_center.Devices d JOIN service_center.Clients c ON c.Id=d.ClientId WHERE (@owner=0 OR d.ClientId=@owner) AND (@q=N'' OR CHARINDEX(@q,CONCAT(c.FullName,N' ',c.Phone,N' ',d.DeviceType,N' ',d.Manufacturer,N' ',d.Model,N' ',d.SerialNumber))>0) ORDER BY d.Id DESC", c);
        cmd.Parameters.AddWithValue("@owner", CustomerOwner(user));
        Text(cmd, "@q", search, 200);
        using var r = await cmd.ExecuteReaderAsync();
        var list = new List<Device>();
        while (await r.ReadAsync())
            list.Add(new(r.GetInt32(0), r.GetInt32(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetString(7), r.GetString(8), r.GetString(9), (byte[])r[10]));
        return list;
    }

    /// <summary>Сохраняет устройство и защищает владельца устройства с заявками от изменения.</summary><param name = "edit">Карточка.</param>
    public async Task<int> SaveDeviceAsync(DeviceEdit edit)
    {
        if (edit.ClientId <= 0)
            throw new ArgumentException("Выберите клиента.");
        string type = WorkflowRules.Required(edit.DeviceType, "Тип устройства", 80), model = WorkflowRules.Required(edit.Model, "Модель", 150);
        string manufacturer = WorkflowRules.Optional(edit.Manufacturer, "Производитель", 80), serial = WorkflowRules.Optional(edit.SerialNumber, "Серийный номер", 100), appearance = WorkflowRules.Optional(edit.Appearance, "Внешний вид", 1000), equipment = WorkflowRules.Optional(edit.Equipment, "Комплектность", 1000);
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        using var tx = c.BeginTransaction();
        var user = await authorization.RequireAsync(c, tx, UserRole.Administrator, UserRole.Receptionist, UserRole.Customer);
        if (user.Role == UserRole.Customer && edit.ClientId != CustomerOwner(user))
            throw new UnauthorizedAccessException("Добавлять можно только свой инструмент.");
        if (edit.Id > 0)
        {
            using var check = new SqlCommand("SELECT ClientId FROM service_center.Devices WITH(UPDLOCK,HOLDLOCK) WHERE Id=@id", c, tx);
            check.Parameters.AddWithValue("@id", edit.Id);
            object? client = await check.ExecuteScalarAsync();
            if (client == null)
                throw new ArgumentException("Устройство не найдено.");
            if (user.Role == UserRole.Customer)
            {
                if (Convert.ToInt32(client) != CustomerOwner(user))
                    throw new UnauthorizedAccessException("Этот инструмент вам недоступен.");
                using var requests = new SqlCommand("SELECT COUNT(*) FROM service_center.Requests WHERE DeviceId=@id", c, tx);
                requests.Parameters.AddWithValue("@id", edit.Id);
                if (Convert.ToInt32(await requests.ExecuteScalarAsync()) > 0)
                    throw new ArgumentException("У инструмента уже есть обращения. Исправление данных согласуйте с приёмщиком.");
            }

            if (Convert.ToInt32(client) != edit.ClientId)
            {
                using var used = new SqlCommand("SELECT COUNT(*) FROM service_center.Requests WHERE DeviceId=@id", c, tx);
                used.Parameters.AddWithValue("@id", edit.Id);
                if (Convert.ToInt32(await used.ExecuteScalarAsync()) > 0)
                    throw new ArgumentException("У устройства уже есть заявки. Владельца менять нельзя.");
            }
        }

        string sql = edit.Id == 0 ? "INSERT service_center.Devices(ClientId,DeviceType,Manufacturer,Model,SerialNumber,Appearance,Equipment) OUTPUT INSERTED.Id VALUES(@client,@type,@manufacturer,@model,@serial,@appearance,@equipment)" : "UPDATE service_center.Devices SET ClientId=@client,DeviceType=@type,Manufacturer=@manufacturer,Model=@model,SerialNumber=@serial,Appearance=@appearance,Equipment=@equipment OUTPUT INSERTED.Id WHERE Id=@id AND Version=@version";
        using var cmd = new SqlCommand(sql, c, tx);
        cmd.Parameters.AddWithValue("@client", edit.ClientId);
        cmd.Parameters.AddWithValue("@id", edit.Id);
        cmd.Parameters.Add("@version", SqlDbType.Timestamp).Value = edit.Version;
        Text(cmd, "@type", type, 80);
        Text(cmd, "@manufacturer", manufacturer, 80);
        Text(cmd, "@model", model, 150);
        Text(cmd, "@serial", serial, 100);
        Text(cmd, "@appearance", appearance, 1000);
        Text(cmd, "@equipment", equipment, 1000);
        object? id = await cmd.ExecuteScalarAsync();
        if (id == null)
            throw new DBConcurrencyException("Карточка изменена другим сотрудником. Закройте её и откройте заново.");
        tx.Commit();
        return Convert.ToInt32(id);
    }

    /// <summary>Возвращает активных мастеров для назначения заявки.</summary>
    public async Task<IReadOnlyList<Employee>> GetMastersAsync()
    {
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        await authorization.RequireAsync(c, null, UserRole.Administrator, UserRole.Receptionist);
        using var cmd = new SqlCommand("SELECT Id,Login,DisplayName FROM service_center.Users WHERE Role=N'Master' AND IsActive=1 ORDER BY DisplayName", c);
        using var r = await cmd.ExecuteReaderAsync();
        var list = new List<Employee>();
        while (await r.ReadAsync())
            list.Add(new(r.GetInt32(0), r.GetString(1), r.GetString(2), UserRole.Master, true));
        return list;
    }

    /// <summary>Мастер получает только свои заявки; остальные роли — общий список.</summary><param name = "search">Поиск.</param><param name = "status">Статус или все.</param>
    public async Task<IReadOnlyList<RepairRequest>> GetRequestsAsync(string search, RepairStatus? status = null)
    {
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        var user = await authorization.RequireAsync(c);
        using var cmd = new SqlCommand(RequestSelect + " WHERE (@master=0 OR r.MasterId=@master) AND (@owner=0 OR d.ClientId=@owner) AND (@status=N'' OR r.Status=@status) AND (@q=N'' OR CHARINDEX(@q,CONCAT(r.Id,N' ',c.FullName,N' ',c.Phone,N' ',d.Manufacturer,N' ',d.Model,N' ',d.SerialNumber))>0) ORDER BY r.Id DESC", c);
        cmd.Parameters.AddWithValue("@master", user.Role == UserRole.Master ? user.Id : 0);
        cmd.Parameters.AddWithValue("@owner", CustomerOwner(user));
        Text(cmd, "@status", status?.ToString() ?? "", 20);
        Text(cmd, "@q", search, 200);
        using var r = await cmd.ExecuteReaderAsync();
        var list = new List<RepairRequest>();
        while (await r.ReadAsync())
            list.Add(ReadRequest(r));
        return list;
    }

    /// <summary>Открывает одну доступную заявку.</summary><param name = "id">Номер.</param>
    public async Task<RepairRequest> GetRequestAsync(int id)
    {
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        var user = await authorization.RequireAsync(c);
        return await ReadByIdAsync(c, null, id, user);
    }

    /// <summary>Атомарно сохраняет заявку и запись истории с проверкой версии и роли.</summary><param name = "edit">Ввод редактора.</param>
    public async Task<int> SaveRequestAsync(RequestEdit edit)
    {
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        using var tx = c.BeginTransaction();
        var user = await authorization.RequireAsync(c, tx);
        // Владение проверяется по свежим данным внутри транзакции, а не по Id из формы.
        using (var device = new SqlCommand("SELECT ClientId FROM service_center.Devices WITH(UPDLOCK,HOLDLOCK) WHERE Id=@id", c, tx))
        {
            device.Parameters.AddWithValue("@id", edit.DeviceId);
            object? owner = await device.ExecuteScalarAsync();
            if (owner == null || (user.Role == UserRole.Customer && Convert.ToInt32(owner) != CustomerOwner(user)))
                throw new UnauthorizedAccessException("Инструмент не найден или недоступен.");
        }

        RepairRequest? before = null;
        if (edit.Id > 0)
        {
            // Блокируется именно изменяемая строка до проверки версии и записи истории.
            using var lockRow = new SqlCommand("SELECT Id FROM service_center.Requests WITH(UPDLOCK,HOLDLOCK) WHERE Id=@id", c, tx);
            lockRow.Parameters.AddWithValue("@id", edit.Id);
            await lockRow.ExecuteScalarAsync();
            before = await ReadByIdAsync(c, tx, edit.Id, user);
            if (!before.Version.SequenceEqual(edit.Version))
                throw new DBConcurrencyException("Заявка уже изменена. Закройте карточку, обновите список и откройте её снова.");
        }

        WorkflowRules.ValidateRequest(user, before, edit);
        if (before == null)
        {
            using var active = new SqlCommand("SELECT COUNT(*) FROM service_center.Requests WHERE DeviceId=@id AND Status NOT IN(N'Closed',N'Cancelled')", c, tx);
            active.Parameters.AddWithValue("@id", edit.DeviceId);
            if (Convert.ToInt32(await active.ExecuteScalarAsync()) > 0)
                throw new ArgumentException("Для этого инструмента уже есть открытая заявка. Откройте её в списке заявок.");
        }

        if (edit.MasterId.HasValue)
        {
            using var master = new SqlCommand("SELECT COUNT(*) FROM service_center.Users WHERE Id=@id AND Role=N'Master' AND IsActive=1", c, tx);
            master.Parameters.AddWithValue("@id", edit.MasterId.Value);
            if (Convert.ToInt32(await master.ExecuteScalarAsync()) != 1)
                throw new ArgumentException("Выбранный мастер недоступен. Назначьте активного мастера.");
        }

        using var cmd = new SqlCommand(edit.Id == 0 ? "INSERT service_center.Requests(DeviceId,MasterId,CreatedById,Status,Problem,Diagnosis,WorkDescription,EstimatedCost,FinalCost,ReceivedAtUtc) OUTPUT INSERTED.Id VALUES(@device,@master,@user,@status,@problem,@diagnosis,@work,@estimated,@final,CASE WHEN @status=N'New' THEN SYSUTCDATETIME() ELSE NULL END)" : "UPDATE service_center.Requests SET ReceivedAtUtc=CASE WHEN Status=N'Submitted' AND @status=N'New' THEN SYSUTCDATETIME() ELSE ReceivedAtUtc END,MasterId=@master,Status=@status,Problem=@problem,Diagnosis=@diagnosis,WorkDescription=@work,EstimatedCost=@estimated,FinalCost=@final,ClosedAtUtc=CASE WHEN @status IN(N'Closed',N'Cancelled') THEN SYSUTCDATETIME() ELSE NULL END OUTPUT INSERTED.Id WHERE Id=@id AND Version=@version", c, tx);
        cmd.Parameters.AddWithValue("@id", edit.Id);
        cmd.Parameters.AddWithValue("@device", edit.DeviceId);
        cmd.Parameters.AddWithValue("@user", user.Id);
        cmd.Parameters.Add("@master", SqlDbType.Int).Value = (object? )edit.MasterId ?? DBNull.Value;
        cmd.Parameters.Add("@version", SqlDbType.Timestamp).Value = edit.Version;
        Text(cmd, "@status", edit.Status.ToString(), 20);
        Text(cmd, "@problem", edit.Problem.Trim(), 2000);
        Text(cmd, "@diagnosis", edit.Diagnosis.Trim(), 2000);
        Text(cmd, "@work", edit.WorkDescription.Trim(), 2000);
        Money(cmd, "@estimated", edit.EstimatedCost);
        Money(cmd, "@final", edit.FinalCost);
        object? id = await cmd.ExecuteScalarAsync();
        if (id == null)
            throw new DBConcurrencyException("Заявка изменена другим сотрудником.");
        int result = Convert.ToInt32(id);
        using var history = new SqlCommand("INSERT service_center.RequestHistory(RequestId,OldStatus,NewStatus,ChangedById,Comment) VALUES(@id,@old,@new,@user,@comment)", c, tx);
        history.Parameters.AddWithValue("@id", result);
        history.Parameters.AddWithValue("@user", user.Id);
        history.Parameters.Add("@old", SqlDbType.NVarChar, 20).Value = (object? )before?.Status.ToString() ?? DBNull.Value;
        Text(history, "@new", edit.Status.ToString(), 20);
        Text(history, "@comment", before == null ? (edit.Status == RepairStatus.Submitted ? "Обращение отправлено клиентом" : "Инструмент принят в сервис") : before.Status != edit.Status ? "Изменён этап выполнения" : before.MasterId != edit.MasterId ? "Изменён назначенный мастер" : "Уточнены сведения о ремонте", 1000);
        await history.ExecuteNonQueryAsync();
        tx.Commit();
        return result;
    }

    /// <summary>История доступна по тем же правилам, что и сама заявка.</summary><param name = "requestId">Номер.</param>
    public async Task<IReadOnlyList<RequestHistoryItem>> GetHistoryAsync(int requestId)
    {
        await initialize();
        await using var c = await createDatabase().OpenAsync();
        var user = await authorization.RequireAsync(c);
        await ReadByIdAsync(c, null, requestId, user);
        using var cmd = new SqlCommand("SELECT h.ChangedAtUtc,u.DisplayName,h.OldStatus,h.NewStatus,h.Comment FROM service_center.RequestHistory h JOIN service_center.Users u ON u.Id=h.ChangedById WHERE RequestId=@id ORDER BY h.Id", c);
        cmd.Parameters.AddWithValue("@id", requestId);
        using var r = await cmd.ExecuteReaderAsync();
        var list = new List<RequestHistoryItem>();
        while (await r.ReadAsync())
            list.Add(new(r.GetDateTime(0), r.GetString(1), r.IsDBNull(2) ? "—" : Labels.Status(Enum.Parse<RepairStatus>(r.GetString(2))), Labels.Status(Enum.Parse<RepairStatus>(r.GetString(3))), r.GetString(4)));
        return list;
    }

    /// <summary>Читает доступную заявку в соединении операции.</summary><param name = "c">Соединение.</param><param name = "tx">Транзакция.</param><param name = "id">Номер.</param><param name = "user">Сотрудник.</param>
    private static async Task<RepairRequest> ReadByIdAsync(SqlConnection c, SqlTransaction? tx, int id, AuthenticatedUser user)
    {
        using var cmd = new SqlCommand(RequestSelect + " WHERE r.Id=@id AND (@master=0 OR r.MasterId=@master) AND (@owner=0 OR d.ClientId=@owner)", c, tx);
        cmd.Parameters.AddWithValue("@id", id);
        cmd.Parameters.AddWithValue("@master", user.Role == UserRole.Master ? user.Id : 0);
        cmd.Parameters.AddWithValue("@owner", CustomerOwner(user));
        using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync())
            throw new UnauthorizedAccessException("Заявка не найдена или недоступна вашей роли.");
        return ReadRequest(r);
    }

    /// <summary>Собирает запись результата запроса.</summary><param name = "r">Строка.</param>
    private static RepairRequest ReadRequest(SqlDataReader r) => new(r.GetInt32(0), r.GetInt32(1), r.IsDBNull(2) ? null : r.GetInt32(2), r.GetInt32(3), r.GetString(4), r.GetString(5), r.GetString(6), r.GetString(7), r.GetString(8), Enum.Parse<RepairStatus>(r.GetString(9)), r.GetString(10), r.GetString(11), r.GetString(12), r.IsDBNull(13) ? null : r.GetDecimal(13), r.IsDBNull(14) ? null : r.GetDecimal(14), r.GetDateTime(15), r.IsDBNull(16) ? null : r.GetDateTime(16), (byte[])r[17], r.GetString(18), r.GetString(19), r.IsDBNull(20) ? null : r.GetDateTime(20));
    private static int CustomerOwner(AuthenticatedUser user) => user.Role == UserRole.Customer ? user.ClientId ?? throw new SessionExpiredException() : 0;
    /// <summary>Добавляет ограниченный текстовый параметр.</summary><param name = "cmd">Команда.</param><param name = "name">Имя.</param><param name = "value">Значение.</param><param name = "size">Длина.</param>
    private static void Text(SqlCommand cmd, string name, string value, int size) => cmd.Parameters.Add(name, SqlDbType.NVarChar, size).Value = value;
    /// <summary>Добавляет денежный параметр с точностью SQL-поля.</summary><param name = "cmd">Команда.</param><param name = "name">Имя.</param><param name = "value">Сумма.</param>
    private static void Money(SqlCommand cmd, string name, decimal? value)
    {
        var p = cmd.Parameters.Add(name, SqlDbType.Decimal);
        p.Precision = 12;
        p.Scale = 2;
        p.Value = (object? )value ?? DBNull.Value;
    }
}
