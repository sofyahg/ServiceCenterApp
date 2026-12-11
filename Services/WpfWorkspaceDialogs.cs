using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Microsoft.Win32;
using ServiceCenterApp.Models;
using ServiceCenterApp.ViewModels;
using ServiceCenterApp.Views;

namespace ServiceCenterApp.Services;
/// <summary>Открывает самостоятельные окна приложения и локальные отчёты.</summary>
public sealed class WpfWorkspaceDialogs : IWorkspaceDialogs
{
    private readonly IWorkflowFacade facade;
    private readonly IClientService clients;
    private readonly IAuthService auth;
    private readonly UserSession session;
    private readonly IErrorLogger logger;
    /// <summary>Связывает окна со службами.</summary><param name = "facade">Заявки.</param><param name = "clients">Клиенты.</param><param name = "auth">Учётные записи.</param><param name = "session">Сессия.</param><param name = "logger">Журнал.</param>
    public WpfWorkspaceDialogs(IWorkflowFacade facade, IClientService clients, IAuthService auth, UserSession session, IErrorLogger logger)
    {
        this.facade = facade;
        this.clients = clients;
        this.auth = auth;
        this.session = session;
        this.logger = logger;
    }

    /// <summary>Открывает устройство.</summary><param name = "device">Карточка или новая.</param>
    public Task<bool> EditDeviceAsync(Device? device) => Task.FromResult(new DeviceWindow(new(facade, clients, device, logger)) { Owner = Application.Current.MainWindow }.ShowDialog() == true);
    /// <summary>Открывает заявку.</summary><param name = "requestId">Номер или новая.</param>
    public Task<bool> EditRequestAsync(int? requestId) => Task.FromResult(new RequestWindow(new(facade, session, requestId, logger)) { Owner = Application.Current.MainWindow }.ShowDialog() == true);
    /// <summary>Открывает сотрудника.</summary><param name = "employee">Карточка или новая.</param>
    public Task<bool> EditEmployeeAsync(Employee? employee) => Task.FromResult(new EmployeeWindow(new(auth, employee, logger)) { Owner = Application.Current.MainWindow }.ShowDialog() == true);
    /// <summary>Открывает собственный пароль.</summary>
    public Task ChangePasswordAsync()
    {
        new PasswordWindow(new(auth, logger))
        {
            Owner = Application.Current.MainWindow
        }.ShowDialog();
        return Task.CompletedTask;
    }

    /// <summary>Показывает неизменяемую историю заявки.</summary><param name = "requestId">Номер.</param>
    public async Task ShowHistoryAsync(int requestId)
    {
        var items = await facade.GetHistoryAsync(requestId);
        var grid = new DataGrid
        {
            ItemsSource = items,
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false
        };
        foreach (var pair in new[]
        {
            ("Дата", "ChangedAt"),
            ("Сотрудник", "EmployeeName"),
            ("Было", "OldStatus"),
            ("Стало", "NewStatus"),
            ("Действие", "Comment")
        }

        )
            grid.Columns.Add(new DataGridTextColumn { Header = pair.Item1, Binding = new System.Windows.Data.Binding(pair.Item2), Width = new DataGridLength(1, DataGridLengthUnitType.Star) });
        new Window
        {
            Title = $"История заявки З-{requestId:00000}",
            Width = 1000,
            Height = 480,
            Owner = Application.Current.MainWindow,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = grid
        }.ShowDialog();
    }

    /// <summary>Показывает квитанцию с ручным выбором печати.</summary><param name = "requestId">Номер.</param>
    public async Task PrintRequestAsync(int requestId)
    {
        var r = await facade.GetRequestAsync(requestId);
        var document = new FlowDocument
        {
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI"),
            FontSize = 14,
            PagePadding = new Thickness(44),
            ColumnWidth = 800
        };
        document.Blocks.Add(new Paragraph(new Run((r.ReceivedAtUtc.HasValue ? "СВОЙ СЕРВИС — КВИТАНЦИЯ" : "СВОЙ СЕРВИС — ОБРАЩЕНИЕ"))) { FontSize = 23, FontWeight = FontWeights.Bold });
        foreach (string text in new[]
        {
            r.Number + " · " + r.StatusName,
            "Обращение создано: " + r.CreatedAt.ToString("dd.MM.yyyy HH:mm"),
            r.ReceivedAtUtc.HasValue ? "Принято в сервис: " + DateTime.SpecifyKind(r.ReceivedAtUtc.Value, DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yyyy HH:mm") : "Инструмент ещё не принят в сервис.",
            "Клиент: " + r.ClientName,
            "Телефон: " + r.ClientPhone,
            "Устройство: " + r.DeviceName,
            "Серийный номер: " + r.SerialNumber,
            "Внешний вид: " + r.Appearance,
            "Комплектность: " + r.Equipment,
            "Неисправность: " + r.Problem,
            "Мастер: " + r.MasterName,
            "Диагностика: " + r.Diagnosis,
            "Выполненные работы: " + r.WorkDescription,
            "Предварительная стоимость: " + (r.EstimatedCost?.ToString("N2") ?? "не определена"),
            "Итоговая стоимость: " + (r.FinalCost?.ToString("N2") ?? "не определена"),
            "Выдано / завершено: " + (r.ClosedAt?.ToString("dd.MM.yyyy HH:mm") ?? "—"),
            "Подпись сотрудника: ____________________",
            "Подпись клиента: ____________________"
        }

        )
            document.Blocks.Add(new Paragraph(new Run(text)));
        var reader = new FlowDocumentReader
        {
            Document = document,
            ViewingMode = FlowDocumentReaderViewingMode.Scroll,
            IsFindEnabled = false
        };
        new Window
        {
            Title = "Квитанция " + r.Number,
            Width = 850,
            Height = 720,
            Owner = Application.Current.MainWindow,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = reader
        }.ShowDialog();
    }

    /// <summary>Сохраняет CSV только после выбора пути пользователем.</summary><param name = "requests">Доступные строки.</param>
    public async Task ExportRequestsAsync(IReadOnlyList<RepairRequest> requests)
    {
        // Повторная проверка не позволяет выгрузить старые строки после смены роли или назначения.
        var ids = requests.Select(x => x.Id).ToHashSet();
        var current = (await facade.GetRequestsAsync("")).Where(x => ids.Contains(x.Id)).ToArray();
        if (current.Length == 0)
            throw new ArgumentException("Выбранные данные больше не доступны. Обновите отчёт.");
        var dialog = new SaveFileDialog
        {
            Title = "Экспорт отчёта",
            Filter = "CSV (*.csv)|*.csv",
            FileName = $"Заявки_{DateTime.Now:yyyyMMdd}.csv",
            AddExtension = true
        };
        if (dialog.ShowDialog(Application.Current.MainWindow) == true)
            await File.WriteAllTextAsync(dialog.FileName, CsvReport.Create(current), new UTF8Encoding(true));
    }

    /// <summary>Открывает краткую инструкцию сотрудника.</summary>
    public void ShowHelp() => MessageBox.Show(Application.Current.MainWindow, "КЛИЕНТ\nНа экране входа выберите «Я клиент — создать кабинет». После регистрации откройте «Мой инструмент», добавьте тип, модель и комплектность. Нажмите «Оставить заявку», выберите инструмент и опишите поломку. Статус «Отправлена» означает обращение, а не физический приём инструмента. Обновляйте список, чтобы увидеть изменения. До приёма можно отменить обращение.\n\nПРИЁМЩИК И АДМИНИСТРАТОР\nДля обращения клиента: после осмотра смените «Отправлена» на «Принята». Для визита без обращения: выберите или создайте клиента, добавьте его инструмент и нажмите «Заявка от клиента». Для зарегистрированного клиента выбирайте его существующую карточку: тогда ремонт будет виден в кабинете. Назначьте мастера. После ремонта выдайте инструмент: «Готова к выдаче» → «Выдана».\n\nМАСТЕР\nДоступны только назначенные вам ремонты. После приёма инструмента заполните диагностику, работы и итоговую стоимость. Этапы идут последовательно. Стоимость и объём работ согласуются с владельцем через сотрудника сервиса.\n\nСОТРУДНИКИ\nАдминистратор создаёт и отключает сотрудников. Удаление истории не предусмотрено. Отчёты доступны сотрудникам, клиент видит только свои заявки.\n\nИстория и квитанция открываются из списка заявок. Для актуальных данных используйте «Файл → Обновить».", "Как пользоваться");
}
