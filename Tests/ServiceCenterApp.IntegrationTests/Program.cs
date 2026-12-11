using System.Data;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using ServiceCenterApp.Data;
using ServiceCenterApp.Models;
using ServiceCenterApp.Services;
using ServiceCenterApp.ViewModels;

namespace FullVerification;
/// <summary>Проверяет настоящие службы на отдельной тестовой базе, не меняя рабочие учётные записи.</summary>
public sealed class VerificationApp : Application
{
    private static readonly string Output = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ServiceCenterApp", "integration-result.txt");
    private readonly List<string> lines = new();
    private int passed;
    private UserSession session = new();
    private IAuthService auth = null !;
    private IClientService clients = null !;
    private IWorkflowFacade facade = null !;
    private string catalog = "";
    /// <summary>Запускает проверку в обычной пользовательской среде WPF.</summary>
    [STAThread]
    public static void Main() => new VerificationApp().Run();
    /// <summary>Отображает ход проверки и открывает тестовый рабочий стол после успеха.</summary>
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/ServiceCenterApp;component/Resources/Theme.xaml") });
        var text = new TextBlock
        {
            Text = "Проверка SQL Server и ролей на отдельной базе...",
            Margin = new Thickness(25),
            TextWrapping = TextWrapping.Wrap
        };
        var progress = new Window
        {
            Title = "Проверка приложения — тестовая база",
            Width = 700,
            Height = 260,
            Content = text
        };
        MainWindow = progress;
        progress.Show();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Output)!);
            await RunScenarioAsync();
            lines.Add($"RESULT: {passed} проверок пройдено, ошибок 0.");
            lines.Add("Рабочая база ServiceCenterAppDb и учётные записи пользователя не менялись этим тестом.");
            await File.WriteAllLinesAsync(Output, lines);
            var logger = new FileErrorLogger();
            var interaction = new WpfUserInteraction();
            var dialogs = new WpfWorkspaceDialogs(facade, clients, auth, session, logger);
            var vm = new WorkspaceViewModel(new ClientsViewModel(clients, interaction, logger), facade, auth, dialogs, session, interaction, logger);
            var workspace = new ServiceCenterApp.Views.MainWindow(vm)
            {
                Title = "ПРОВЕРКА — Свой сервис (отдельная база)"
            };
            MainWindow = workspace;
            workspace.Show();
            progress.Close();
        }
        catch (Exception ex)
        {
            lines.Add("FAIL: " + ex);
            await File.WriteAllLinesAsync(Output, lines);
            text.Text = "Проверка остановилась: " + ex.Message + "\nПодробности: " + Output;
        }
    }

    /// <summary>Проверяет полный сценарий приёма, ремонта и выдачи.</summary>
    private async Task RunScenarioAsync()
    {
        catalog = "ServiceCenterApp_Verification_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        lines.Add("База проверки: " + catalog);
        string server = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Server.txt")).Trim();
        await VerifyLegacyMigrationAsync(server, catalog + "_Legacy");
        var initializer = new ClientDatabaseInitializer(() => server, catalog);
        Func<Database> database = () => new Database(server, catalog);
        var gate = new AuthorizationGate(session);
        auth = new SqlAuthService(database, initializer.EnsureReadyAsync, gate, session);
        clients = new SqlClientService(database, initializer.EnsureReadyAsync, gate);
        facade = new WorkflowFacade(database, initializer.EnsureReadyAsync, gate);
        string password = "Verify!" + Guid.NewGuid().ToString("N");
        Check("Чистая база требует создания первого администратора", await auth.NeedsSetupAsync());
        var admin = await auth.CreateFirstAdminAsync("verify.admin", "Тестовый администратор", password);
        Check("Первый администратор создан", admin.Role == UserRole.Administrator && !await auth.NeedsSetupAsync());
        await Reject<ArgumentException>("Повторное первоначальное создание запрещено", () => auth.CreateFirstAdminAsync("another.admin", "Тест", password));
        await auth.SaveEmployeeAsync(new(0, "verify.reception", "Тестовый приёмщик", UserRole.Receptionist, true, password));
        await auth.SaveEmployeeAsync(new(0, "verify.master1", "Тестовый мастер 1", UserRole.Master, true, password));
        await auth.SaveEmployeeAsync(new(0, "verify.master2", "Тестовый мастер 2", UserRole.Master, true, password));
        var employees = await auth.GetEmployeesAsync();
        var reception = employees.Single(x => x.Role == UserRole.Receptionist);
        var master1 = employees.Single(x => x.Login == "verify.master1");
        var master2 = employees.Single(x => x.Login == "verify.master2");
        Check("Администратор создаёт сотрудников с тремя ролями", employees.Count == 4);
        await Reject<ArgumentException>("Дубликат логина запрещён", () => auth.SaveEmployeeAsync(new(0, "verify.master1", "Дубликат", UserRole.Master, true, password)));
        await Reject<ArgumentException>("Собственное отключение администратора запрещено", () => auth.SaveEmployeeAsync(new(admin.Id, admin.Login, admin.DisplayName, UserRole.Administrator, false, "")));
        await auth.LoginAsync(reception.Login, password);
        await Reject<UnauthorizedAccessException>("Приёмщик не читает управление сотрудниками", () => auth.GetEmployeesAsync());
        await Reject<UnauthorizedAccessException>("Приёмщик не создаёт администратора", () => auth.SaveEmployeeAsync(new(0, "bad.admin", "Тест", UserRole.Administrator, true, password)));
        var client = await clients.SaveClientAsync(new(0, "Проверочный клиент", "0000000000"));
        var updated = await clients.SaveClientAsync(client with { Phone = "0000000001" });
        Check("Клиент добавляется и изменяется без дубликата", updated.Id == client.Id && (await clients.GetClientsAsync("")).Count == 1);
        int deviceId = await facade.SaveDeviceAsync(new(0, client.Id, "Ноутбук", "Учебный", "Модель 1", "TEST-001", "Без повреждений", "Зарядное устройство", []));
        var device = (await facade.GetDevicesAsync("TEST-001")).Single();
        Check("Устройство связано с правильным клиентом", device.Id == deviceId && device.ClientId == client.Id);
        await facade.SaveDeviceAsync(new(device.Id, device.ClientId, device.DeviceType, device.Manufacturer, device.Model, device.SerialNumber, "Проверено при приёме", device.Equipment, device.Version));
        await Reject<DBConcurrencyException>("Старая версия устройства не перезаписывает новую", () => facade.SaveDeviceAsync(new(device.Id, device.ClientId, device.DeviceType, device.Manufacturer, device.Model, device.SerialNumber, "Старая правка", device.Equipment, device.Version)));
        int requestId = await facade.SaveRequestAsync(new(0, deviceId, master1.Id, RepairStatus.New, "Не включается", "", "", 2000, null, []));
        var request = await facade.GetRequestAsync(requestId);
        Check("Новая заявка сохранена и видна приёмщику", request.Status == RepairStatus.New && request.MasterId == master1.Id);
        Check("Создание заявки записывает историю", (await facade.GetHistoryAsync(requestId)).Count == 1);
        await Reject<ArgumentException>("Нельзя перескочить к выдаче", () => facade.SaveRequestAsync(Edit(request, RepairStatus.Closed)));
        Check("Отклонённая операция не меняет историю", (await facade.GetHistoryAsync(requestId)).Count == 1);
        await auth.LoginAsync(master2.Login, password);
        Check("Другой мастер не видит чужую заявку", (await facade.GetRequestsAsync("")).Count == 0);
        await Reject<UnauthorizedAccessException>("Прямое открытие чужой заявки запрещено", () => facade.GetRequestAsync(requestId));
        await Reject<UnauthorizedAccessException>("История чужой заявки недоступна", () => facade.GetHistoryAsync(requestId));
        await auth.LoginAsync(master1.Login, password);
        Check("Назначенный мастер видит свою заявку", (await facade.GetRequestsAsync("")).Single().Id == requestId);
        await Reject<UnauthorizedAccessException>("Мастер не получает общий список клиентов", () => clients.GetClientsAsync(""));
        await Reject<UnauthorizedAccessException>("Мастер не меняет общий каталог устройств", () => facade.GetDevicesAsync(""));
        await Reject<UnauthorizedAccessException>("Мастер не создаёт новую заявку", () => facade.SaveRequestAsync(new(0, deviceId, master1.Id, RepairStatus.New, "Тест", "", "", null, null, [])));
        await facade.SaveRequestAsync(Edit(request, RepairStatus.Diagnosis));
        await Reject<DBConcurrencyException>("Старая версия заявки защищена от перезаписи", () => facade.SaveRequestAsync(Edit(request, RepairStatus.Diagnosis)));
        request = await facade.GetRequestAsync(requestId);
        await Reject<UnauthorizedAccessException>("Мастер не переписывает неисправность клиента", () => facade.SaveRequestAsync(Edit(request, RepairStatus.Diagnosis)with { Problem = "Другой текст" }));
        await Reject<ArgumentException>("Перед ремонтом нужна диагностика", () => facade.SaveRequestAsync(Edit(request, RepairStatus.Repair)));
        await facade.SaveRequestAsync(Edit(request, RepairStatus.Repair)with { Diagnosis = "Проверен блок питания" });
        request = await facade.GetRequestAsync(requestId);
        await Reject<ArgumentException>("Готовность без работ и суммы запрещена", () => facade.SaveRequestAsync(Edit(request, RepairStatus.Ready)));
        await facade.SaveRequestAsync(Edit(request, RepairStatus.Ready)with { WorkDescription = "Восстановлено питание", FinalCost = 2500 });
        request = await facade.GetRequestAsync(requestId);
        await Reject<UnauthorizedAccessException>("Мастер не выдаёт устройство клиенту", () => facade.SaveRequestAsync(Edit(request, RepairStatus.Closed)));
        await auth.LoginAsync(reception.Login, password);
        await facade.SaveRequestAsync(Edit(request, RepairStatus.Closed));
        request = await facade.GetRequestAsync(requestId);
        Check("Выдача фиксирует статус и дату", request.Status == RepairStatus.Closed && request.ClosedAtUtc.HasValue);
        var history = await facade.GetHistoryAsync(requestId);
        Check("Все пять этапов отражены в истории", history.Count == 5 && history.All(x => x.EmployeeName.Length > 0));
        await Reject<ArgumentException>("Завершённую заявку нельзя вернуть в работу", () => facade.SaveRequestAsync(Edit(request, RepairStatus.New)));
        Check("Поиск находит заявку по клиенту", (await facade.GetRequestsAsync("Проверочный")).Count == 1);
        Check("Фильтр исключает чужой статус", (await facade.GetRequestsAsync("", RepairStatus.New)).Count == 0);
        var other = await clients.SaveClientAsync(new(0, "Другой проверочный клиент", "1111111111"));
        device = (await facade.GetDevicesAsync("")).Single();
        await Reject<ArgumentException>("Владельца устройства с историей менять нельзя", () => facade.SaveDeviceAsync(new(device.Id, other.Id, device.DeviceType, device.Manufacturer, device.Model, device.SerialNumber, device.Appearance, device.Equipment, device.Version)));
        Check("CSV содержит данные и русский статус", CsvReport.Create([request]).Contains("Выдана"));
        await auth.LoginAsync(admin.Login, password);
        await auth.SaveEmployeeAsync(new(master1.Id, master1.Login, master1.DisplayName, UserRole.Master, false, ""));
        await Reject<ArgumentException>("Отключённый сотрудник не входит", () => auth.LoginAsync(master1.Login, password));
        await auth.LoginAsync(admin.Login, password);
        var oldSession = session.Current!;
        await Reject<ArgumentException>("Смена пароля требует старый пароль", () => auth.ChangePasswordAsync("wrong", password));
        string newPassword = "Changed!" + Guid.NewGuid().ToString("N");
        await auth.ChangePasswordAsync(password, newPassword);
        session.Start(oldSession);
        await Reject<SessionExpiredException>("Старая сессия аннулирована после смены пароля", () => auth.GetEmployeesAsync());
        await Reject<ArgumentException>("Старый пароль больше не работает", () => auth.LoginAsync(admin.Login, password));
        await auth.LoginAsync(admin.Login, newPassword);
        Check("Новый пароль даёт рабочую сессию", (await auth.GetEmployeesAsync()).Count == 4);
        for (int i = 0; i < 5; i++)
            await Reject<ArgumentException>($"Неудачная попытка входа {i + 1}", () => auth.LoginAsync(master2.Login, "WrongPassword123"));
        await Reject<ArgumentException>("После пяти ошибок действует временная блокировка", () => auth.LoginAsync(master2.Login, password));
        await auth.LoginAsync(admin.Login, newPassword);
        var restartedInitializer = new ClientDatabaseInitializer(() => server, catalog);
        await restartedInitializer.EnsureReadyAsync();
        Check("Повторный запуск миграции сохраняет клиента и заявку", (await clients.GetClientsAsync("")).Count == 2 && (await facade.GetRequestsAsync("")).Count == 1);
        var authAfterRestart = new SqlAuthService(database, restartedInitializer.EnsureReadyAsync, gate, session);
        await authAfterRestart.LoginAsync(admin.Login, newPassword);
        Check("Данные доступны через заново созданные службы", (await facade.GetRequestAsync(requestId)).FinalCost == 2500);
        await CustomerScenarioAsync(admin, newPassword, master1, password);
    }

    /// <summary>Проверяет изоляцию двух клиентов, онлайн-приём и передачу работы сотрудникам.</summary>
    private async Task CustomerScenarioAsync(AuthenticatedUser admin, string adminPassword, Employee master, string masterPassword)
    {
        string password = "Customer!" + Guid.NewGuid().ToString("N");
        var first = await auth.RegisterCustomerAsync("client.one", "Ирина Тестовая", "9000000001", password);
        Check("Саморегистрация выдаёт только роль клиента", first.Role == UserRole.Customer && first.ClientId > 0);
        Check("Клиент видит одну собственную карточку", (await clients.GetClientsAsync("")).Single().Id == first.ClientId);
        Check("Новый кабинет не получает старые инструменты и заявки", (await facade.GetDevicesAsync("")).Count == 0 && (await facade.GetRequestsAsync("")).Count == 0);
        await Reject<UnauthorizedAccessException>("Клиент не читает чужую заявку по номеру", () => facade.GetRequestAsync(1));
        await Reject<UnauthorizedAccessException>("Клиент не читает чужую историю", () => facade.GetHistoryAsync(1));
        await Reject<UnauthorizedAccessException>("Клиент не видит сотрудников", () => auth.GetEmployeesAsync());
        await Reject<UnauthorizedAccessException>("Клиент не получает список мастеров", () => facade.GetMastersAsync());
        await Reject<UnauthorizedAccessException>("Клиент не меняет чужую карточку клиента", () => clients.SaveClientAsync(new(1, "Подмена", "9000000001")));
        await Reject<UnauthorizedAccessException>("Клиент не создаёт инструмент на чужого владельца", () => facade.SaveDeviceAsync(new(0, 1, "Дрель", "Марка", "Модель", "", "", "", [])));
        await Reject<UnauthorizedAccessException>("Клиент не меняет чужой инструмент", () => facade.SaveDeviceAsync(new(1, first.ClientId!.Value, "Дрель", "Марка", "Модель", "", "", "", [])));
        int tool = await facade.SaveDeviceAsync(new(0, first.ClientId!.Value, "Перфоратор", "Makita", "HR2470", "TEST-CLIENT-1", "Потёртости корпуса", "Кейс", []));
        var draft = new RequestEdit(0, tool, null, RepairStatus.Submitted, "Не работает удар", "", "", null, null, []);
        await Reject<UnauthorizedAccessException>("Клиент не назначает мастера", () => facade.SaveRequestAsync(draft with { MasterId = master.Id }));
        await Reject<UnauthorizedAccessException>("Клиент не задаёт стоимость ремонта", () => facade.SaveRequestAsync(draft with { FinalCost = 1 }));
        await Reject<UnauthorizedAccessException>("Клиент не подтверждает приём инструмента", () => facade.SaveRequestAsync(draft with { Status = RepairStatus.New }));
        int sentId = await facade.SaveRequestAsync(draft);
        var sent = await facade.GetRequestAsync(sentId);
        Check("Онлайн-заявка отправлена без фиктивной даты приёма", sent.Status == RepairStatus.Submitted && sent.CreatedById == first.Id && sent.ReceivedAtUtc == null);
        await Reject<ArgumentException>("Повторная открытая заявка на тот же инструмент запрещена", () => facade.SaveRequestAsync(draft));
        var second = await auth.RegisterCustomerAsync("client.two", "Олег Тестовый", "9000000001", password);
        Check("Совпадение телефона не объединяет кабинеты", second.ClientId != first.ClientId && (await facade.GetRequestsAsync("")).Count == 0);
        await Reject<UnauthorizedAccessException>("Второй клиент не открывает чужую онлайн-заявку", () => facade.GetRequestAsync(sentId));
        await Reject<UnauthorizedAccessException>("Подмена Id при отмене чужой заявки отклоняется", () => facade.SaveRequestAsync(Edit(sent, RepairStatus.Cancelled)));
        await Reject<UnauthorizedAccessException>("Нельзя отправить заявку на чужой инструмент", () => facade.SaveRequestAsync(draft));
        int secondTool = await facade.SaveDeviceAsync(new(0, second.ClientId!.Value, "Шуруповёрт", "Bosch", "GSR 120", "TEST-CLIENT-2", "", "Аккумулятор", []));
        Check("Поиск инструментов не раскрывает чужой серийный номер", (await facade.GetDevicesAsync("TEST-CLIENT-1")).Count == 0);
        await auth.LoginAsync(first.Login, password);
        Check("Связь кабинета и владельца сохраняется при входе", session.Current!.ClientId == first.ClientId);
        await Reject<UnauthorizedAccessException>("Клиент не меняет содержание уже отправленной заявки", () => facade.SaveRequestAsync(Edit(sent, RepairStatus.Submitted)with { Problem = "Подмена" }));
        await facade.SaveRequestAsync(Edit(sent, RepairStatus.Cancelled));
        Check("Клиент может отменить непринятое обращение", (await facade.GetRequestAsync(sentId)).Status == RepairStatus.Cancelled);
        int repeat = await facade.SaveRequestAsync(draft);
        var pending = await facade.GetRequestAsync(repeat);
        await auth.LoginAsync(admin.Login, adminPassword);
        Check("Администратор видит клиентские обращения", (await facade.GetRequestsAsync("")).Any(x => x.Id == repeat));
        await Reject<UnauthorizedAccessException>("Клиента нельзя повысить через карточку сотрудника", () => auth.SaveEmployeeAsync(new(first.Id, first.Login, first.DisplayName, UserRole.Administrator, true, "")));
        await auth.SaveEmployeeAsync(new(master.Id, master.Login, master.DisplayName, UserRole.Master, true, ""));
        // Приёмщик может назначить мастера заранее, но сам мастер приём не подтверждает.
        await facade.SaveRequestAsync(Edit(pending, RepairStatus.Submitted)with { MasterId = master.Id });
        pending = await facade.GetRequestAsync(repeat);
        await auth.LoginAsync(master.Login, masterPassword);
        await Reject<UnauthorizedAccessException>("Мастер не подтверждает приём онлайн-обращения", () => facade.SaveRequestAsync(Edit(pending, RepairStatus.New)));
        await auth.LoginAsync(admin.Login, adminPassword);
        await facade.SaveRequestAsync(Edit(pending, RepairStatus.New));
        pending = await facade.GetRequestAsync(repeat);
        await auth.LoginAsync(first.Login, password);
        Check("Клиент видит подтверждение и дату фактического приёма", (await facade.GetRequestAsync(repeat)).Status == RepairStatus.New && pending.ReceivedAtUtc.HasValue);
        await Reject<UnauthorizedAccessException>("Клиент не отменяет инструмент после приёма", () => facade.SaveRequestAsync(Edit(pending, RepairStatus.Cancelled)));
        var toolCard = (await facade.GetDevicesAsync("")).Single();
        await Reject<ArgumentException>("Клиент не переписывает инструмент с историей", () => facade.SaveDeviceAsync(new(toolCard.Id, toolCard.ClientId, toolCard.DeviceType, toolCard.Manufacturer, "Подмена модели", toolCard.SerialNumber, toolCard.Appearance, toolCard.Equipment, toolCard.Version)));
        await auth.LoginAsync(master.Login, masterPassword);
        await facade.SaveRequestAsync(Edit(pending, RepairStatus.Diagnosis));
        pending = await facade.GetRequestAsync(repeat);
        await facade.SaveRequestAsync(Edit(pending, RepairStatus.Repair)with { Diagnosis = "Износ ударного механизма" });
        pending = await facade.GetRequestAsync(repeat);
        await facade.SaveRequestAsync(Edit(pending, RepairStatus.Ready)with { WorkDescription = "Замена ударного механизма", FinalCost = 3200 });
        await auth.LoginAsync(first.Login, password);
        var ready = await facade.GetRequestAsync(repeat);
        Check("Клиент видит готовность, диагностику, работы и стоимость", ready.Status == RepairStatus.Ready && ready.FinalCost == 3200 && ready.Diagnosis.Length > 0 && ready.WorkDescription.Length > 0);
        Check("Владелец читает историю собственного ремонта", (await facade.GetHistoryAsync(repeat)).Count >= 5);
        await Reject<UnauthorizedAccessException>("Клиент не оформляет самостоятельную выдачу", () => facade.SaveRequestAsync(Edit(ready, RepairStatus.Closed)));
        await auth.LoginAsync(admin.Login, adminPassword);
        await facade.SaveRequestAsync(Edit(ready, RepairStatus.Closed));
        int staffCreated = await facade.SaveRequestAsync(new(0, secondTool, null, RepairStatus.New, "Искрит двигатель", "", "", 1500, null, []));
        Check("Администратор оформляет ремонт от имени зарегистрированного клиента", (await facade.GetRequestAsync(staffCreated)).CreatedById == admin.Id);
        await auth.LoginAsync(second.Login, password);
        Check("Заявка администратора видна владельцу инструмента", (await facade.GetRequestsAsync("")).Single().Id == staffCreated);
        await Reject<ArgumentException>("Занятый логин нельзя зарегистрировать повторно", () => auth.RegisterCustomerAsync(first.Login, "Дубликат", "1234567890", password));
        await auth.LoginAsync(first.Login, password);
        Check("Клиент видит выданную заявку в архиве", (await facade.GetRequestAsync(repeat)).Status == RepairStatus.Closed);
    }

    private async Task VerifyLegacyMigrationAsync(string server, string legacyCatalog)
    {
        await new Database(server, "master").ExecuteAsync($"CREATE DATABASE [{legacyCatalog}]");
        var db = new Database(server, legacyCatalog);
        await db.ExecuteAsync(await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Data", "Migrations", "002_FullApplication.sql")));
        await db.ExecuteAsync("""
            INSERT service_center.Clients(FullName,Phone) VALUES(N'Клиент старой версии',N'1234567890');
            INSERT service_center.Users(Login,DisplayName,PasswordHash,PasswordSalt,PasswordIterations,Role)
            VALUES(N'legacy.admin',N'Администратор старой версии',CONVERT(varbinary(32),REPLICATE(CHAR(0),32)),CONVERT(varbinary(32),REPLICATE(CHAR(0),32)),600000,N'Administrator');
            INSERT service_center.Devices(ClientId,DeviceType,Manufacturer,Model,SerialNumber,Appearance,Equipment)
            VALUES(1,N'Дрель',N'Марка',N'Модель',N'LEGACY-1',N'',N'');
            INSERT service_center.Requests(DeviceId,CreatedById,Status,Problem,Diagnosis,WorkDescription)
            VALUES(1,1,N'New',N'Не включается',N'',N'');
            """);
        var migration = new ClientDatabaseInitializer(() => server, legacyCatalog);
        await migration.EnsureReadyAsync();
        await new ClientDatabaseInitializer(() => server, legacyCatalog).EnsureReadyAsync();
        var rows = await db.QueryAsync("SELECT r.Status,r.ReceivedAtUtc,c.FullName FROM service_center.Requests r JOIN service_center.Devices d ON d.Id=r.DeviceId JOIN service_center.Clients c ON c.Id=d.ClientId");
        Check("Миграция старой базы сохраняет заявку и владельца", rows.Rows.Count == 1 && (string)rows.Rows[0]["FullName"] == "Клиент старой версии");
        Check("Старому принятому ремонту сохранена дата приёма", rows.Rows[0]["ReceivedAtUtc"] != DBNull.Value);
        var versions = await db.QueryAsync("SELECT Version FROM service_center.SchemaVersions ORDER BY Version");
        Check("Повторная миграция не дублирует данные и версии схемы", versions.Rows.Count == 3);
    }

    /// <summary>Создаёт изменения без изменения остальных полей.</summary>
    private static RequestEdit Edit(RepairRequest r, RepairStatus status) => new(r.Id, r.DeviceId, r.MasterId, status, r.Problem, r.Diagnosis, r.WorkDescription, r.EstimatedCost, r.FinalCost, r.Version);
    /// <summary>Фиксирует успешное условие.</summary>
    private void Check(string name, bool value)
    {
        if (!value)
            throw new Exception(name);
        passed++;
        lines.Add("PASS: " + name);
    }

    /// <summary>Проверяет обязательный запрет операции.</summary>
    private async Task Reject<T>(string name, Func<Task> action)
        where T : Exception
    {
        try
        {
            await action();
        }
        catch (T)
        {
            passed++;
            lines.Add("PASS: " + name);
            return;
        }

        throw new Exception("Ожидался запрет: " + name);
    }
}
