using System.ComponentModel;
using System.Windows;
using ServiceCenterApp.ViewModels;

namespace ServiceCenterApp.Views;

/// <summary>Представление раздела клиентов: только события жизненного цикла окна.</summary>
public partial class MainWindow : Window
{
    private readonly ClientsViewModel viewModel;
    private bool initialized;

    /// <summary>Создаёт окно и задаёт источник привязок.</summary>
    /// <param name="viewModel">Состояние и команды раздела клиентов.</param>
    public MainWindow(ClientsViewModel viewModel)
    {
        InitializeComponent();
        this.viewModel = viewModel;
        DataContext = viewModel;
    }

    /// <summary>Запускает первоначальную загрузку один раз.</summary>
    /// <param name="sender">Окно.</param><param name="e">Событие загрузки.</param>
    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (initialized) return;
        initialized = true;
        await viewModel.LoadCommand.ExecuteAsync();
    }

    /// <summary>Предотвращает закрытие во время записи или потерю несохранённого ввода.</summary>
    /// <param name="sender">Окно.</param><param name="e">Возможность отменить закрытие.</param>
    private void Window_Closing(object? sender, CancelEventArgs e) => e.Cancel = !viewModel.CanClose();

    /// <summary>Закрывает окно через стандартный механизм WPF.</summary>
    /// <param name="sender">Меню.</param><param name="e">Событие.</param>
    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
}
