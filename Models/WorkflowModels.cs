namespace ServiceCenterApp.Models;
/// <summary>Роли сотрудников; проверяются службами при каждой операции.</summary>
public enum UserRole
{
    Administrator,
    Receptionist,
    Master,
    Customer
}

/// <summary>Жизненный цикл ремонта.</summary>
public enum RepairStatus
{
    New,
    Diagnosis,
    Repair,
    Ready,
    Closed,
    Cancelled,
    Submitted
}

/// <summary>Сотрудник без секретных данных.</summary>
public sealed record Employee(int Id, string Login, string DisplayName, UserRole Role, bool IsActive)
{
    public string RoleName => Labels.Role(Role);
    public string ActivityName => IsActive ? "Работает" : "Отключён";
}

/// <summary>Проверенная сессия; штамп аннулируется при смене пароля, роли или активности.</summary>
public sealed record AuthenticatedUser(int Id, string Login, string DisplayName, UserRole Role, Guid SecurityStamp, int? ClientId = null);
/// <summary>Параметры создания или изменения сотрудника.</summary>
public sealed record EmployeeEdit(int Id, string Login, string DisplayName, UserRole Role, bool IsActive, string NewPassword);
/// <summary>Карточка устройства клиента.</summary>
public sealed record Device(int Id, int ClientId, string ClientName, string ClientPhone, string DeviceType, string Manufacturer, string Model, string SerialNumber, string Appearance, string Equipment, byte[] Version)
{
    public string Display => $"{ClientName} — {DeviceType} {Manufacturer} {Model} (№ {Id})";
    public string DeviceName => $"{DeviceType} {Manufacturer} {Model}";
}

/// <summary>Ввод формы устройства; исходная версия используется против потери чужих изменений.</summary>
public sealed record DeviceEdit(int Id, int ClientId, string DeviceType, string Manufacturer, string Model, string SerialNumber, string Appearance, string Equipment, byte[] Version);
/// <summary>Заявка вместе с данными, необходимыми сотруднику.</summary>
public sealed record RepairRequest(int Id, int DeviceId, int? MasterId, int CreatedById, string ClientName, string ClientPhone, string DeviceName, string SerialNumber, string MasterName, RepairStatus Status, string Problem, string Diagnosis, string WorkDescription, decimal? EstimatedCost, decimal? FinalCost, DateTime CreatedAtUtc, DateTime? ClosedAtUtc, byte[] Version, string Appearance = "", string Equipment = "", DateTime? ReceivedAtUtc = null)
{
    public string Number => $"З-{Id:00000}";
    public string StatusName => Labels.Status(Status);
    public DateTime CreatedAt => DateTime.SpecifyKind(CreatedAtUtc, DateTimeKind.Utc).ToLocalTime();
    public DateTime? ClosedAt => ClosedAtUtc is DateTime d ? DateTime.SpecifyKind(d, DateTimeKind.Utc).ToLocalTime() : null;
}

/// <summary>Данные редактора заявки.</summary>
public sealed record RequestEdit(int Id, int DeviceId, int? MasterId, RepairStatus Status, string Problem, string Diagnosis, string WorkDescription, decimal? EstimatedCost, decimal? FinalCost, byte[] Version);
/// <summary>Неизменяемая запись аудита.</summary>
public sealed record RequestHistoryItem(DateTime ChangedAtUtc, string EmployeeName, string OldStatus, string NewStatus, string Comment)
{
    public DateTime ChangedAt => DateTime.SpecifyKind(ChangedAtUtc, DateTimeKind.Utc).ToLocalTime();
}

/// <summary>Элемент выпадающего списка.</summary>
public sealed record Choice<T>(T Value, string Name);
/// <summary>Русские подписи значений предметной области.</summary>
public static class Labels
{
    /// <summary>Название роли.</summary><param name = "role">Роль.</param>
    public static string Role(UserRole role) => role switch
    {
        UserRole.Administrator => "Администратор",
        UserRole.Receptionist => "Приёмщик",
        UserRole.Master => "Мастер",
        UserRole.Customer => "Клиент",
        _ => throw new ArgumentException("Неизвестная роль.")};
    /// <summary>Название состояния.</summary><param name = "status">Состояние.</param>
    public static string Status(RepairStatus status) => status switch
    {
        RepairStatus.New => "Принята",
        RepairStatus.Submitted => "Отправлена",
        RepairStatus.Diagnosis => "На диагностике",
        RepairStatus.Repair => "В ремонте",
        RepairStatus.Ready => "Готова к выдаче",
        RepairStatus.Closed => "Выдана",
        RepairStatus.Cancelled => "Отменена",
        _ => throw new ArgumentException("Неизвестный статус.")};
    public static Choice<UserRole>[] Roles => Enum.GetValues<UserRole>().Where(x => x != UserRole.Customer).Select(x => new Choice<UserRole>(x, Role(x))).ToArray();
    public static Choice<RepairStatus>[] Statuses => Enum.GetValues<RepairStatus>().Select(x => new Choice<RepairStatus>(x, Status(x))).ToArray();
}
