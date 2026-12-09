using System.Windows;
using ServiceCenterApp.Data;
using ServiceCenterApp.Models;
using ServiceCenterApp.Services;
using ServiceCenterApp.ViewModels;
using ServiceCenterApp.Views;

namespace ServiceCenterApp;
/// <summary>Собирает зависимости, управляет входом и выходом из рабочего пространства.</summary>
public partial class App : Application
{
    private readonly UserSession session = new();
    private IAuthService auth = null !;
    private IClientService clients = null !;
    private IWorkflowFacade facade = null !;
    private IErrorLogger logger = null !;
    private bool switching;
    /// <summary>Запускает окно входа, не открывая рабочие данные без сессии.</summary><param name = "e">Аргументы.</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        var culture = System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = culture;
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = culture;
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var initializer = new ClientDatabaseInitializer();
        Func<Database> database = () => new Database(ServerConfiguration.LoadServer(), ClientDatabaseInitializer.DatabaseName);
        var gate = new AuthorizationGate(session);
        logger = new SessionErrorLogger(new FileErrorLogger(), session);
        auth = new SqlAuthService(database, initializer.EnsureReadyAsync, gate, session);
        clients = new SqlClientService(database, initializer.EnsureReadyAsync, gate);
        facade = new WorkflowFacade(database, initializer.EnsureReadyAsync, gate);
        session.SignedOut += (_, _) => Dispatcher.BeginInvoke(new Action(ShowLogin));
        ShowLogin();
    }

    /// <summary>Открывает вход и закрывает прошлое рабочее пространство.</summary>
    private void ShowLogin()
    {
        if (switching)
            return;
        switching = true;
        Window? old = MainWindow;
        var vm = new LoginViewModel(auth, logger);
        var window = new LoginWindow(vm);
        vm.Authenticated += () => Dispatcher.BeginInvoke(new Action(ShowWorkspace));
        window.Closed += (_, _) =>
        {
            if (!switching)
                Shutdown();
        };
        MainWindow = window;
        window.Show();
        if (old is Views.MainWindow workspace)
            workspace.ForceClose = true;
        if (old is LoginWindow login)
            login.ForceClose = true;
        old?.Close();
        switching = false;
    }

    /// <summary>Создаёт рабочие страницы после успешной проверки пароля.</summary>
    private void ShowWorkspace()
    {
        if (session.Current == null)
            return;
        switching = true;
        Window? old = MainWindow;
        var interaction = new WpfUserInteraction();
        var dialogs = new WpfWorkspaceDialogs(facade, clients, auth, session, logger);
        var vm = new WorkspaceViewModel(new ClientsViewModel(clients, interaction, logger), facade, auth, dialogs, session, interaction, logger, new JsonWorkspaceStateStore());
        var window = new Views.MainWindow(vm);
        vm.LogoutRequested += session.End;
        window.Closed += (_, _) =>
        {
            if (!switching)
                Shutdown();
        };
        MainWindow = window;
        window.Show();
        if (old is LoginWindow login)
            login.ForceClose = true;
        old?.Close();
        switching = false;
    }
}
