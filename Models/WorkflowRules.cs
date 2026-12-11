namespace ServiceCenterApp.Models;
/// <summary>Контракт паттерна «Состояние»; разрешённые переходы определяются объектом состояния.</summary>
public interface IRequestState
{
    IReadOnlyList<RepairStatus> Next { get; }
}

/// <summary>Онлайн-обращение ожидает физического приёма инструмента.</summary>
public sealed class SubmittedRequestState : IRequestState
{
    public IReadOnlyList<RepairStatus> Next => [RepairStatus.New, RepairStatus.Cancelled];
}

/// <summary>Заявка принята.</summary>
public sealed class NewRequestState : IRequestState
{
    public IReadOnlyList<RepairStatus> Next => [RepairStatus.Diagnosis, RepairStatus.Cancelled];
}

/// <summary>Выполняется диагностика.</summary>
public sealed class DiagnosisRequestState : IRequestState
{
    public IReadOnlyList<RepairStatus> Next => [RepairStatus.Repair, RepairStatus.Cancelled];
}

/// <summary>Выполняется ремонт.</summary>
public sealed class RepairRequestState : IRequestState
{
    public IReadOnlyList<RepairStatus> Next => [RepairStatus.Ready];
}

/// <summary>Устройство готово к выдаче.</summary>
public sealed class ReadyRequestState : IRequestState
{
    public IReadOnlyList<RepairStatus> Next => [RepairStatus.Closed];
}

/// <summary>Жизненный цикл завершён.</summary>
public sealed class TerminalRequestState : IRequestState
{
    public IReadOnlyList<RepairStatus> Next => [];
}

/// <summary>Правила ремонтов, пригодные для модульного тестирования.</summary>
public static class WorkflowRules
{
    /// <summary>Выбирает поведение состояния.</summary><param name = "status">Текущий статус.</param>
    public static IRequestState State(RepairStatus status) => status switch
    {
        RepairStatus.Submitted => new SubmittedRequestState(),
        RepairStatus.New => new NewRequestState(),
        RepairStatus.Diagnosis => new DiagnosisRequestState(),
        RepairStatus.Repair => new RepairRequestState(),
        RepairStatus.Ready => new ReadyRequestState(),
        RepairStatus.Closed or RepairStatus.Cancelled => new TerminalRequestState(),
        _ => throw new ArgumentException("Неизвестный статус.")};
    /// <summary>Может ли роль управлять приёмом.</summary><param name = "role">Роль.</param>
    public static bool IsCoordinator(UserRole role) => role is UserRole.Administrator or UserRole.Receptionist;
    /// <summary>Обязательное поле с ограничением длины.</summary><param name = "text">Ввод.</param><param name = "field">Поле.</param><param name = "max">Длина.</param>
    public static string Required(string text, string field, int max)
    {
        text = text.Trim();
        if (text.Length == 0 || text.Length > max)
            throw new ArgumentException($"«{field}»: от 1 до {max} символов.");
        return text;
    }

    /// <summary>Проверяет необязательный текст.</summary><param name = "text">Ввод.</param><param name = "field">Поле.</param><param name = "max">Длина.</param>
    public static string Optional(string text, string field, int max)
    {
        text = text.Trim();
        if (text.Length > max)
            throw new ArgumentException($"«{field}»: максимум {max} символов.");
        return text;
    }

    /// <summary>Проверяет точность и диапазон денежных сумм.</summary><param name = "cost">Сумма.</param>
    public static void CheckCost(decimal? cost)
    {
        if (cost < 0 || cost > 9999999999.99m || (cost.HasValue && decimal.Round(cost.Value, 2) != cost))
            throw new ArgumentException("Стоимость: неотрицательное число до 9 999 999 999,99, не более двух знаков после запятой.");
    }

    /// <summary>Проверяет права и допустимость сохранения заявки.</summary>
    /// <param name = "user">Проверенный сотрудник.</param><param name = "before">Исходная заявка.</param><param name = "edit">Изменения.</param>
    public static void ValidateRequest(AuthenticatedUser user, RepairRequest? before, RequestEdit edit)
    {
        if (user.Role == UserRole.Customer)
        {
            if (before == null)
            {
                if (edit.Status != RepairStatus.Submitted || edit.MasterId != null || edit.EstimatedCost != null || edit.FinalCost != null || edit.Diagnosis != "" || edit.WorkDescription != "")
                    throw new UnauthorizedAccessException("Клиент отправляет только описание поломки своего инструмента.");
            }
            else
            {
                if (before.Status != RepairStatus.Submitted || edit.Status != RepairStatus.Cancelled || edit.DeviceId != before.DeviceId || edit.MasterId != before.MasterId || edit.Problem != before.Problem || edit.Diagnosis != before.Diagnosis || edit.WorkDescription != before.WorkDescription || edit.EstimatedCost != before.EstimatedCost || edit.FinalCost != before.FinalCost)
                    throw new UnauthorizedAccessException("Можно отменить только своё обращение, ещё не принятое в сервис.");
            }
        }

        if (!Enum.IsDefined(edit.Status))
            throw new ArgumentException("Неизвестный статус.");
        if (edit.DeviceId <= 0)
            throw new ArgumentException("Выберите устройство клиента.");
        Required(edit.Problem, "Неисправность", 2000);
        Optional(edit.Diagnosis, "Диагностика", 2000);
        Optional(edit.WorkDescription, "Работы", 2000);
        CheckCost(edit.EstimatedCost);
        CheckCost(edit.FinalCost);
        if (before == null)
        {
            if (!IsCoordinator(user.Role) && user.Role != UserRole.Customer)
                throw new UnauthorizedAccessException("Создавать заявки может только приёмщик или администратор.");
            if (edit.Status != (user.Role == UserRole.Customer ? RepairStatus.Submitted : RepairStatus.New))
                throw new ArgumentException("Новая заявка получает статус «Новая».");
        }
        else
        {
            if (before.Status is RepairStatus.Closed or RepairStatus.Cancelled)
                throw new ArgumentException("Завершённая заявка доступна только для просмотра.");
            if (edit.DeviceId != before.DeviceId)
                throw new ArgumentException("Устройство сохранённой заявки менять нельзя. Создайте новое обращение.");
            if (edit.Status != before.Status && !State(before.Status).Next.Contains(edit.Status))
                throw new ArgumentException("Этот переход статуса запрещён.");
            if (user.Role == UserRole.Master)
            {
                if (before.Status == RepairStatus.Submitted)
                    throw new UnauthorizedAccessException("Сначала приёмщик должен принять инструмент в сервис.");
                if (before.MasterId != user.Id)
                    throw new UnauthorizedAccessException("Заявка назначена другому мастеру.");
                if (before.Status == RepairStatus.Ready || edit.Status is RepairStatus.Closed or RepairStatus.Cancelled)
                    throw new UnauthorizedAccessException("Выдачу и отмену оформляет приёмщик.");
                if (edit.MasterId != before.MasterId || edit.Problem != before.Problem || edit.EstimatedCost != before.EstimatedCost)
                    throw new UnauthorizedAccessException("Мастер изменяет только диагностику, работы, итоговую стоимость и этап ремонта.");
            }
        }

        if (edit.Status is RepairStatus.Diagnosis or RepairStatus.Repair or RepairStatus.Ready or RepairStatus.Closed)
            if (edit.MasterId is null)
                throw new ArgumentException("Перед диагностикой назначьте мастера.");
        if (edit.Status is RepairStatus.Repair or RepairStatus.Ready or RepairStatus.Closed)
            Required(edit.Diagnosis, "Результат диагностики", 2000);
        if (edit.Status is RepairStatus.Ready or RepairStatus.Closed)
        {
            Required(edit.WorkDescription, "Выполненные работы", 2000);
            if (edit.FinalCost is null)
                throw new ArgumentException("Укажите итоговую стоимость. Бесплатный ремонт — 0.");
        }
    }
}
