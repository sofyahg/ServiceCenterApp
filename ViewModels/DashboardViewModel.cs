using System.Collections.ObjectModel;
using ServiceCenterApp.Infrastructure;
using ServiceCenterApp.Models;
using ServiceCenterApp.Services;

namespace ServiceCenterApp.ViewModels;

/// <summary>Стартовый экран с настоящим количеством и последними карточками клиентов.</summary>
public sealed class DashboardViewModel : ObservableObject
{
    private readonly IClientService service;
    private readonly IErrorLogger logger;
    private bool isBusy, isError;
    private int totalClients;
    private string statusMessage = "Загрузка рабочего стола...";
    private Client? selectedClient;

    /// <summary>Создаёт стартовый экран.</summary><param name="service">Доступ к клиентам.</param><param name="logger">Журнал ошибок.</param>
    public DashboardViewModel(IClientService service, IErrorLogger logger)
    {
        this.service = service;
        this.logger = logger;
        LoadCommand = new AsyncRelayCommand(LoadAsync, ReportError, () => !IsBusy);
    }

    public AsyncRelayCommand LoadCommand { get; }
    public ObservableCollection<Client> RecentClients { get; } = new();
    public int TotalClients { get => totalClients; private set { if (SetProperty(ref totalClients, value)) OnPropertyChanged(nameof(ClientCountLabel)); } }
    public string ClientCountLabel
    {
        get
        {
            int lastTwo = TotalClients % 100, last = TotalClients % 10;
            string word = lastTwo is >= 11 and <= 14 ? "карточек" : last == 1 ? "карточка" : last is >= 2 and <= 4 ? "карточки" : "карточек";
            return word + " в базе";
        }
    }
    public Client? SelectedClient { get => selectedClient; set => SetProperty(ref selectedClient, value); }
    public bool IsBusy { get => isBusy; private set { if (SetProperty(ref isBusy, value)) { OnPropertyChanged(nameof(IsEmpty)); LoadCommand.NotifyCanExecuteChanged(); } } }
    public bool IsError { get => isError; private set { if (SetProperty(ref isError, value)) OnPropertyChanged(nameof(IsEmpty)); } }
    public string StatusMessage { get => statusMessage; private set => SetProperty(ref statusMessage, value); }
    public bool IsEmpty => !IsBusy && !IsError && RecentClients.Count == 0;

    /// <summary>Обновляет данные без вымышленных показателей заявок.</summary>
    private async Task LoadAsync()
    {
        IsBusy = true; IsError = false; StatusMessage = "Обновляем рабочий стол...";
        try
        {
            var clients = await service.GetClientsAsync("");
            TotalClients = clients.Count;
            SelectedClient = null;
            RecentClients.Clear();
            foreach (var client in clients.OrderByDescending(c => c.Id).Take(4)) RecentClients.Add(client);
            StatusMessage = "Данные обновлены. Можно начинать работу.";
        }
        finally { IsBusy = false; OnPropertyChanged(nameof(IsEmpty)); }
    }

    /// <summary>Сохраняет ошибку и показывает возможность повторного запроса.</summary><param name="error">Ошибка операции.</param>
    private void ReportError(Exception error)
    {
        logger.Log(error); IsError = true;
        StatusMessage = error is ArgumentException ? error.Message : "Не удалось загрузить данные. Проверьте подключение и нажмите «Обновить».";
    }
}
