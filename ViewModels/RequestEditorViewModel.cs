using System.Collections.ObjectModel;
using System.Globalization;
using ServiceCenterApp.Infrastructure;
using ServiceCenterApp.Models;
using ServiceCenterApp.Services;

namespace ServiceCenterApp.ViewModels;
/// <summary>Редактор заявки с доступными роли полями и переходами статуса.</summary>
public sealed class RequestEditorViewModel : EditorViewModel
{
    private readonly IWorkflowFacade facade;
    private readonly UserSession session;
    private readonly int? requestId;
    private RepairRequest? original;
    private int deviceId, masterId;
    private RepairStatus status;
    private string problem = "", diagnosis = "", work = "", estimated = "", final = "";
    private bool loaded;
    /// <summary>Создаёт редактор.</summary><param name = "facade">Фасад.</param><param name = "session">Сессия.</param><param name = "requestId">Номер или новая.</param><param name = "logger">Журнал.</param>
    public RequestEditorViewModel(IWorkflowFacade facade, UserSession session, int? requestId, IErrorLogger logger) : base(logger)
    {
        this.facade = facade;
        this.session = session;
        this.requestId = requestId;
        LoadCommand = Command(LoadAsync);
        SaveCommand = Command(SaveAsync, () => loaded && CanEdit);
    }

    public AsyncRelayCommand LoadCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }
    public ObservableCollection<Device> Devices { get; } = new();
    public ObservableCollection<Employee> Masters { get; } = new();
    public ObservableCollection<Choice<RepairStatus>> StatusOptions { get; } = new();
    public string Title => original == null ? "Приём новой заявки" : $"Заявка {original.Number}";
    public string ClientInfo => original == null ? "Выберите устройство. В списке указано имя владельца." : $"{original.ClientName} · {original.ClientPhone}";
    public bool IsCoordinator => session.Current != null && WorkflowRules.IsCoordinator(session.Current.Role);
    public bool CanEdit => !requestId.HasValue ? IsCoordinator : original != null && original.Status is not (RepairStatus.Closed or RepairStatus.Cancelled) && !(session.Current?.Role == UserRole.Master && original.Status == RepairStatus.Ready);
    public bool CanChangeIntake => CanEdit && IsCoordinator;
    public bool CanChooseDevice => CanChangeIntake && !requestId.HasValue;
    public string ReadOnlyHint => CanEdit ? "Сохранение фиксирует автора и время изменений." : "Заявка доступна только для просмотра. Готовые устройства выдаёт приёмщик.";
    public int DeviceId { get => deviceId; set => SetProperty(ref deviceId, value); }
    public int MasterId { get => masterId; set => SetProperty(ref masterId, value); }
    public RepairStatus Status { get => status; set => SetProperty(ref status, value); }
    public string Problem { get => problem; set => SetProperty(ref problem, value); }
    public string Diagnosis { get => diagnosis; set => SetProperty(ref diagnosis, value); }
    public string WorkDescription { get => work; set => SetProperty(ref work, value); }
    public string EstimatedCost { get => estimated; set => SetProperty(ref estimated, value); }
    public string FinalCost { get => final; set => SetProperty(ref final, value); }
    public override bool IsDirty => loaded && (original == null ? DeviceId > 0 || MasterId > 0 || Problem != "" || Diagnosis != "" || WorkDescription != "" || EstimatedCost != "" || FinalCost != "" : DeviceId != original.DeviceId || MasterId != (original.MasterId ?? 0) || Status != original.Status || Problem != original.Problem || Diagnosis != original.Diagnosis || WorkDescription != original.WorkDescription || EstimatedCost != Format(original.EstimatedCost) || FinalCost != Format(original.FinalCost));

    /// <summary>Перечитывает заявку, права и справочники перед редактированием.</summary>
    private async Task LoadAsync()
    {
        if (requestId.HasValue)
            original = await facade.GetRequestAsync(requestId.Value);
        if (IsCoordinator)
        {
            var devices = await facade.GetDevicesAsync("");
            foreach (var d in devices)
                Devices.Add(d);
            Masters.Add(new(0, "", "Не назначен", UserRole.Master, true));
            foreach (var e in await facade.GetMastersAsync())
                Masters.Add(e);
        }
        else if (original != null)
        {
            Devices.Add(new(original.DeviceId, 0, original.ClientName, original.ClientPhone, "", "", original.DeviceName, original.SerialNumber, "", "", []));
            Masters.Add(new(original.MasterId ?? 0, "", original.MasterName, UserRole.Master, true));
        }

        if (original != null)
        {
            DeviceId = original.DeviceId;
            MasterId = original.MasterId ?? 0;
            Status = original.Status;
            Problem = original.Problem;
            Diagnosis = original.Diagnosis;
            WorkDescription = original.WorkDescription;
            EstimatedCost = Format(original.EstimatedCost);
            FinalCost = Format(original.FinalCost);
        }
        else
        {
            Status = RepairStatus.New;
            MasterId = 0;
        }

        StatusOptions.Clear();
        StatusOptions.Add(new(Status, Labels.Status(Status)));
        if (original != null && CanEdit)
            foreach (var next in WorkflowRules.State(original.Status).Next)
                if (IsCoordinator || next is not (RepairStatus.Cancelled or RepairStatus.Closed))
                    StatusOptions.Add(new(next, Labels.Status(next)));
        loaded = true;
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(ClientInfo));
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanChangeIntake));
        OnPropertyChanged(nameof(CanChooseDevice));
        OnPropertyChanged(nameof(ReadOnlyHint));
        StatusMessage = Devices.Count == 0 ? "Сначала добавьте клиента и устройство." : "Меняйте этап последовательно. Требования проверяются при сохранении.";
    }

    /// <summary>Проверяет ввод суммы и сохраняет через фасад.</summary>
    private async Task SaveAsync()
    {
        await facade.SaveRequestAsync(new(original?.Id ?? 0, DeviceId, MasterId == 0 ? null : MasterId, Status, Problem, Diagnosis, WorkDescription, ParseCost(EstimatedCost), ParseCost(FinalCost), original?.Version ?? []));
        Finish();
    }

    /// <summary>Преобразует сумму независимо от запятой или точки.</summary><param name = "text">Ввод.</param>
    public static decimal? ParseCost(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        if (!decimal.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var amount))
            throw new ArgumentException("Стоимость вводится числом, например 1500,50.");
        WorkflowRules.CheckCost(amount);
        return amount;
    }

    /// <summary>Формат суммы поля.</summary><param name = "cost">Сумма.</param>
    private static string Format(decimal? cost) => cost?.ToString("0.00", CultureInfo.GetCultureInfo("ru-RU")) ?? "";
}
