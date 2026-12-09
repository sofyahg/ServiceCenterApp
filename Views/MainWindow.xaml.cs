using System.ComponentModel;
using System.Windows;
using ServiceCenterApp.ViewModels;

namespace ServiceCenterApp.Views;
/// <summary>Представление раздела клиентов: только события жизненного цикла окна.</summary>
public partial class MainWindow : Window
{
    private readonly WorkspaceViewModel viewModel;
    private bool initialized;
    public bool ForceClose { get; set; }

    /// <summary>Создаёт окно и задаёт источник привязок.</summary>
    /// <param name = "viewModel">Состояние и команды раздела клиентов.</param>
    public MainWindow(WorkspaceViewModel viewModel)
    {
        InitializeComponent();
        this.viewModel = viewModel;
        DataContext = viewModel;
        Width = Math.Clamp(double.IsFinite(viewModel.InitialState.Width) ? viewModel.InitialState.Width : 1260, MinWidth, Math.Max(MinWidth, SystemParameters.WorkArea.Width));
        Height = Math.Clamp(double.IsFinite(viewModel.InitialState.Height) ? viewModel.InitialState.Height : 770, MinHeight, Math.Max(MinHeight, SystemParameters.WorkArea.Height));
        if (viewModel.InitialState.Maximized)
            WindowState = WindowState.Maximized;
    }

    /// <summary>Запускает первоначальную загрузку один раз.</summary>
    /// <param name = "sender">Окно.</param><param name = "e">Событие загрузки.</param>
    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (initialized)
            return;
        initialized = true;
        await viewModel.InitializeCommand.ExecuteAsync();
    }

    /// <summary>Предотвращает закрытие во время записи или потерю несохранённого ввода.</summary>
    /// <param name = "sender">Окно.</param><param name = "e">Возможность отменить закрытие.</param>
    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        e.Cancel = !ForceClose && !viewModel.CanClose();
        if (!e.Cancel)
            viewModel.SaveUiState(RestoreBounds.Width, RestoreBounds.Height, WindowState == WindowState.Maximized);
    }

    /// <summary>Закрывает окно через стандартный механизм WPF.</summary>
    /// <param name = "sender">Меню.</param><param name = "e">Событие.</param>
    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
}
