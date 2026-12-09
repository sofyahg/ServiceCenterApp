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
public sealed class VerificationApp:Application
{
    private static readonly string Output=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ServiceCenterApp","integration-result.txt");
    private readonly List<string> lines=new();
    private int passed;
    private UserSession session=new();
    private IAuthService auth=null!;private IClientService clients=null!;private IWorkflowFacade facade=null!;
    private string catalog="";

    /// <summary>Запускает проверку в обычной пользовательской среде WPF.</summary>
    [STAThread]
    public static void Main()=>new VerificationApp().Run();

    /// <summary>Отображает ход проверки и открывает тестовый рабочий стол после успеха.</summary>
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("pack://application:,,,/ServiceCenterApp;component/Resources/Theme.xaml")});
        var text=new TextBlock{Text="Проверка SQL Server и ролей на отдельной базе...",Margin=new Thickness(25),TextWrapping=TextWrapping.Wrap};
        var progress=new Window{Title="Проверка приложения — тестовая база",Width=700,Height=260,Content=text};MainWindow=progress;progress.Show();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Output)!);
            await RunScenarioAsync();
            lines.Add($"RESULT: {passed} проверок пройдено, ошибок 0.");
            lines.Add("Рабочая база ServiceCenterAppDb и учётные записи пользователя не менялись этим тестом.");
            await File.WriteAllLinesAsync(Output,lines);
            var logger=new FileErrorLogger();var interaction=new WpfUserInteraction();
            var dialogs=new WpfWorkspaceDialogs(facade,clients,auth,session,logger);
            var vm=new WorkspaceViewModel(new ClientsViewModel(clients,interaction,logger),facade,auth,dialogs,session,interaction,logger);
            var workspace=new ServiceCenterApp.Views.MainWindow(vm){Title="ПРОВЕРКА — Свой сервис (отдельная база)"};MainWindow=workspace;workspace.Show();progress.Close();
        }
        catch(Exception ex)
        {
            lines.Add("FAIL: "+ex);await File.WriteAllLinesAsync(Output,lines);text.Text="Проверка остановилась: "+ex.Message+"\nПодробности: "+Output;
        }
    }

    /// <summary>Проверяет полный сценарий приёма, ремонта и выдачи.</summary>
    private async Task RunScenarioAsync()
    {
        catalog="ServiceCenterApp_Verification_"+DateTime.Now.ToString("yyyyMMdd_HHmmss");
        lines.Add("База проверки: "+catalog);
        string server=File.ReadAllText(Path.Combine(AppContext.BaseDirectory,"Server.txt")).Trim();
        var initializer=new ClientDatabaseInitializer(()=>server,catalog);
        Func<Database> database=()=>new Database(server,catalog);
        var gate=new AuthorizationGate(session);
        auth=new SqlAuthService(database,initializer.EnsureReadyAsync,gate,session);
        clients=new SqlClientService(database,initializer.EnsureReadyAsync,gate);
        facade=new WorkflowFacade(database,initializer.EnsureReadyAsync,gate);
        string password="Verify!"+Guid.NewGuid().ToString("N");
        Check("Чистая база требует создания первого администратора",await auth.NeedsSetupAsync());
        var admin=await auth.CreateFirstAdminAsync("verify.admin","Тестовый администратор",password);
        Check("Первый администратор создан",admin.Role==UserRole.Administrator&&!await auth.NeedsSetupAsync());
        await Reject<ArgumentException>("Повторное первоначальное создание запрещено",()=>auth.CreateFirstAdminAsync("another.admin","Тест",password));
        await auth.SaveEmployeeAsync(new(0,"verify.reception","Тестовый приёмщик",UserRole.Receptionist,true,password));
        await auth.SaveEmployeeAsync(new(0,"verify.master1","Тестовый мастер 1",UserRole.Master,true,password));
        await auth.SaveEmployeeAsync(new(0,"verify.master2","Тестовый мастер 2",UserRole.Master,true,password));
        var employees=await auth.GetEmployeesAsync();var reception=employees.Single(x=>x.Role==UserRole.Receptionist);var master1=employees.Single(x=>x.Login=="verify.master1");var master2=employees.Single(x=>x.Login=="verify.master2");
        Check("Администратор создаёт сотрудников с тремя ролями",employees.Count==4);
        await Reject<ArgumentException>("Дубликат логина запрещён",()=>auth.SaveEmployeeAsync(new(0,"verify.master1","Дубликат",UserRole.Master,true,password)));
        await Reject<ArgumentException>("Собственное отключение администратора запрещено",()=>auth.SaveEmployeeAsync(new(admin.Id,admin.Login,admin.DisplayName,UserRole.Administrator,false,"")));
        await auth.LoginAsync(reception.Login,password);
        await Reject<UnauthorizedAccessException>("Приёмщик не читает управление сотрудниками",()=>auth.GetEmployeesAsync());
        await Reject<UnauthorizedAccessException>("Приёмщик не создаёт администратора",()=>auth.SaveEmployeeAsync(new(0,"bad.admin","Тест",UserRole.Administrator,true,password)));
        var client=await clients.SaveClientAsync(new(0,"Проверочный клиент","0000000000"));
        var updated=await clients.SaveClientAsync(client with{Phone="0000000001"});
        Check("Клиент добавляется и изменяется без дубликата",updated.Id==client.Id&&(await clients.GetClientsAsync("")).Count==1);
        int deviceId=await facade.SaveDeviceAsync(new(0,client.Id,"Ноутбук","Учебный","Модель 1","TEST-001","Без повреждений","Зарядное устройство",[]));
        var device=(await facade.GetDevicesAsync("TEST-001")).Single();
        Check("Устройство связано с правильным клиентом",device.Id==deviceId&&device.ClientId==client.Id);
        await facade.SaveDeviceAsync(new(device.Id,device.ClientId,device.DeviceType,device.Manufacturer,device.Model,device.SerialNumber,"Проверено при приёме",device.Equipment,device.Version));
        await Reject<DBConcurrencyException>("Старая версия устройства не перезаписывает новую",()=>facade.SaveDeviceAsync(new(device.Id,device.ClientId,device.DeviceType,device.Manufacturer,device.Model,device.SerialNumber,"Старая правка",device.Equipment,device.Version)));
        int requestId=await facade.SaveRequestAsync(new(0,deviceId,master1.Id,RepairStatus.New,"Не включается","","",2000,null,[]));
        var request=await facade.GetRequestAsync(requestId);
        Check("Новая заявка сохранена и видна приёмщику",request.Status==RepairStatus.New&&request.MasterId==master1.Id);
        Check("Создание заявки записывает историю",(await facade.GetHistoryAsync(requestId)).Count==1);
        await Reject<ArgumentException>("Нельзя перескочить к выдаче",()=>facade.SaveRequestAsync(Edit(request,RepairStatus.Closed)));
        Check("Отклонённая операция не меняет историю",(await facade.GetHistoryAsync(requestId)).Count==1);
        await auth.LoginAsync(master2.Login,password);
        Check("Другой мастер не видит чужую заявку",(await facade.GetRequestsAsync("")).Count==0);
        await Reject<UnauthorizedAccessException>("Прямое открытие чужой заявки запрещено",()=>facade.GetRequestAsync(requestId));
        await Reject<UnauthorizedAccessException>("История чужой заявки недоступна",()=>facade.GetHistoryAsync(requestId));
        await auth.LoginAsync(master1.Login,password);
        Check("Назначенный мастер видит свою заявку",(await facade.GetRequestsAsync("")).Single().Id==requestId);
        await Reject<UnauthorizedAccessException>("Мастер не получает общий список клиентов",()=>clients.GetClientsAsync(""));
        await Reject<UnauthorizedAccessException>("Мастер не меняет общий каталог устройств",()=>facade.GetDevicesAsync(""));
        await Reject<UnauthorizedAccessException>("Мастер не создаёт новую заявку",()=>facade.SaveRequestAsync(new(0,deviceId,master1.Id,RepairStatus.New,"Тест","","",null,null,[])));
        await facade.SaveRequestAsync(Edit(request,RepairStatus.Diagnosis));
        await Reject<DBConcurrencyException>("Старая версия заявки защищена от перезаписи",()=>facade.SaveRequestAsync(Edit(request,RepairStatus.Diagnosis)));
        request=await facade.GetRequestAsync(requestId);
        await Reject<UnauthorizedAccessException>("Мастер не переписывает неисправность клиента",()=>facade.SaveRequestAsync(Edit(request,RepairStatus.Diagnosis) with{Problem="Другой текст"}));
        await Reject<ArgumentException>("Перед ремонтом нужна диагностика",()=>facade.SaveRequestAsync(Edit(request,RepairStatus.Repair)));
        await facade.SaveRequestAsync(Edit(request,RepairStatus.Repair) with{Diagnosis="Проверен блок питания"});
        request=await facade.GetRequestAsync(requestId);
        await Reject<ArgumentException>("Готовность без работ и суммы запрещена",()=>facade.SaveRequestAsync(Edit(request,RepairStatus.Ready)));
        await facade.SaveRequestAsync(Edit(request,RepairStatus.Ready) with{WorkDescription="Восстановлено питание",FinalCost=2500});
        request=await facade.GetRequestAsync(requestId);
        await Reject<UnauthorizedAccessException>("Мастер не выдаёт устройство клиенту",()=>facade.SaveRequestAsync(Edit(request,RepairStatus.Closed)));
        await auth.LoginAsync(reception.Login,password);
        await facade.SaveRequestAsync(Edit(request,RepairStatus.Closed));
        request=await facade.GetRequestAsync(requestId);
        Check("Выдача фиксирует статус и дату",request.Status==RepairStatus.Closed&&request.ClosedAtUtc.HasValue);
        var history=await facade.GetHistoryAsync(requestId);
        Check("Все пять этапов отражены в истории",history.Count==5&&history.All(x=>x.EmployeeName.Length>0));
        await Reject<ArgumentException>("Завершённую заявку нельзя вернуть в работу",()=>facade.SaveRequestAsync(Edit(request,RepairStatus.New)));
        Check("Поиск находит заявку по клиенту",(await facade.GetRequestsAsync("Проверочный")).Count==1);
        Check("Фильтр исключает чужой статус",(await facade.GetRequestsAsync("",RepairStatus.New)).Count==0);
        var other=await clients.SaveClientAsync(new(0,"Другой проверочный клиент","1111111111"));
        device=(await facade.GetDevicesAsync("")).Single();
        await Reject<ArgumentException>("Владельца устройства с историей менять нельзя",()=>facade.SaveDeviceAsync(new(device.Id,other.Id,device.DeviceType,device.Manufacturer,device.Model,device.SerialNumber,device.Appearance,device.Equipment,device.Version)));
        Check("CSV содержит данные и русский статус",CsvReport.Create([request]).Contains("Выдана"));
        await auth.LoginAsync(admin.Login,password);
        await auth.SaveEmployeeAsync(new(master1.Id,master1.Login,master1.DisplayName,UserRole.Master,false,""));
        await Reject<ArgumentException>("Отключённый сотрудник не входит",()=>auth.LoginAsync(master1.Login,password));
        await auth.LoginAsync(admin.Login,password);
        var oldSession=session.Current!;
        await Reject<ArgumentException>("Смена пароля требует старый пароль",()=>auth.ChangePasswordAsync("wrong",password));
        string newPassword="Changed!"+Guid.NewGuid().ToString("N");await auth.ChangePasswordAsync(password,newPassword);
        session.Start(oldSession);
        await Reject<SessionExpiredException>("Старая сессия аннулирована после смены пароля",()=>auth.GetEmployeesAsync());
        await Reject<ArgumentException>("Старый пароль больше не работает",()=>auth.LoginAsync(admin.Login,password));
        await auth.LoginAsync(admin.Login,newPassword);
        Check("Новый пароль даёт рабочую сессию",(await auth.GetEmployeesAsync()).Count==4);
        for(int i=0;i<5;i++)await Reject<ArgumentException>($"Неудачная попытка входа {i+1}",()=>auth.LoginAsync(master2.Login,"WrongPassword123"));
        await Reject<ArgumentException>("После пяти ошибок действует временная блокировка",()=>auth.LoginAsync(master2.Login,password));
        await auth.LoginAsync(admin.Login,newPassword);
        var restartedInitializer=new ClientDatabaseInitializer(()=>server,catalog);
        await restartedInitializer.EnsureReadyAsync();
        Check("Повторный запуск миграции сохраняет клиента и заявку",(await clients.GetClientsAsync("")).Count==2&&(await facade.GetRequestsAsync("")).Count==1);
        var authAfterRestart=new SqlAuthService(database,restartedInitializer.EnsureReadyAsync,gate,session);
        await authAfterRestart.LoginAsync(admin.Login,newPassword);
        Check("Данные доступны через заново созданные службы",(await facade.GetRequestAsync(requestId)).FinalCost==2500);
    }

    /// <summary>Создаёт изменения без изменения остальных полей.</summary>
    private static RequestEdit Edit(RepairRequest r,RepairStatus status)=>new(r.Id,r.DeviceId,r.MasterId,status,r.Problem,r.Diagnosis,r.WorkDescription,r.EstimatedCost,r.FinalCost,r.Version);
    /// <summary>Фиксирует успешное условие.</summary>
    private void Check(string name,bool value){if(!value)throw new Exception(name);passed++;lines.Add("PASS: "+name);}
    /// <summary>Проверяет обязательный запрет операции.</summary>
    private async Task Reject<T>(string name,Func<Task> action)where T:Exception
    {try{await action();}catch(T){passed++;lines.Add("PASS: "+name);return;}throw new Exception("Ожидался запрет: "+name);}
}
