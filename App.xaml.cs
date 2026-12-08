using System.Windows;
using ServiceCenterApp.Data;
using ServiceCenterApp.Services;
using ServiceCenterApp.ViewModels;
using ServiceCenterApp.Views;

namespace ServiceCenterApp;

/// <summary>Точка сборки зависимостей приложения; SQL не находится в коде окна.</summary>
public partial class App : Application
{
    /// <summary>Создаёт службы, ViewModel и главное представление.</summary>
    /// <param name="e">Аргументы запуска.</param>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var initializer = new ClientDatabaseInitializer();
        var service = new SqlClientService(
            () => new Database(ServerConfiguration.LoadServer(), ClientDatabaseInitializer.DatabaseName),
            initializer.EnsureReadyAsync);
        var logger = new FileErrorLogger();
        var clients = new ClientsViewModel(service, new WpfUserInteraction(), logger);
        var dashboard = new DashboardViewModel(service, logger);
        var viewModel = new MainViewModel(clients, dashboard, logger);
        MainWindow = new MainWindow(viewModel);
        MainWindow.Show();
    }
}
