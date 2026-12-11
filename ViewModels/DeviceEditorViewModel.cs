using System.Collections.ObjectModel;
using ServiceCenterApp.Infrastructure;
using ServiceCenterApp.Models;
using ServiceCenterApp.Services;

namespace ServiceCenterApp.ViewModels;
/// <summary>Создание и изменение устройства в отдельном окне.</summary>
public sealed class DeviceEditorViewModel : EditorViewModel
{
    private readonly IWorkflowFacade facade;
    private readonly IClientService clients;
    private readonly Device? original;
    private int clientId;
    private string type = "", manufacturer = "", model = "", serial = "", appearance = "", equipment = "";
    /// <summary>Создаёт редактор.</summary><param name = "facade">Операции.</param><param name = "clients">Клиенты.</param><param name = "original">Исходная карточка.</param><param name = "logger">Журнал.</param>
    public DeviceEditorViewModel(IWorkflowFacade facade, IClientService clients, Device? original, IErrorLogger logger) : base(logger)
    {
        this.facade = facade;
        this.clients = clients;
        this.original = original;
        if (original != null)
        {
            clientId = original.ClientId;
            type = original.DeviceType;
            manufacturer = original.Manufacturer;
            model = original.Model;
            serial = original.SerialNumber;
            appearance = original.Appearance;
            equipment = original.Equipment;
        }

        LoadCommand = Command(async () =>
        {
            var list = await clients.GetClientsAsync("");
            Clients.Clear();
            foreach (var c in list)
                Clients.Add(c);
            if (original == null && list.Count == 1)
                ClientId = list[0].Id;
            OnPropertyChanged(nameof(ClientId));
            StatusMessage = list.Count == 0 ? "Сначала добавьте клиента в основном окне." : "Укажите тип инструмента, модель и комплектность. Если есть обращение, изменение карточки клиентом ограничено.";
        });
        SaveCommand = Command(async () =>
        {
            await facade.SaveDeviceAsync(new(original?.Id ?? 0, ClientId, DeviceType, Manufacturer, Model, SerialNumber, Appearance, Equipment, original?.Version ?? []));
            Finish();
        }, () => ClientId > 0 && !string.IsNullOrWhiteSpace(DeviceType) && !string.IsNullOrWhiteSpace(Model));
    }

    public string Title => original == null ? "Новый инструмент" : $"Инструмент № {original.Id}";
    public ObservableCollection<Client> Clients { get; } = new();
    public AsyncRelayCommand LoadCommand { get; }
    public AsyncRelayCommand SaveCommand { get; }
    public int ClientId { get => clientId; set => SetProperty(ref clientId, value); }
    public string DeviceType { get => type; set => SetProperty(ref type, value); }
    public string Manufacturer { get => manufacturer; set => SetProperty(ref manufacturer, value); }
    public string Model { get => model; set => SetProperty(ref model, value); }
    public string SerialNumber { get => serial; set => SetProperty(ref serial, value); }
    public string Appearance { get => appearance; set => SetProperty(ref appearance, value); }
    public string Equipment { get => equipment; set => SetProperty(ref equipment, value); }
    public override bool IsDirty => original == null ? ClientId > 0 || DeviceType != "" || Manufacturer != "" || Model != "" || SerialNumber != "" || Appearance != "" || Equipment != "" : ClientId != original.ClientId || DeviceType != original.DeviceType || Manufacturer != original.Manufacturer || Model != original.Model || SerialNumber != original.SerialNumber || Appearance != original.Appearance || Equipment != original.Equipment;
}
