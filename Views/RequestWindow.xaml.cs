using System.ComponentModel;
using System.Windows;
using ServiceCenterApp.ViewModels;

namespace ServiceCenterApp.Views;
/// <summary>Отдельное окно редактирования; бизнес-операции находятся во ViewModel.</summary>
public partial class RequestWindow : Window
{
    private readonly RequestEditorViewModel viewModel;
    /// <summary>Связывает окно с редактором.</summary><param name = "viewModel">Редактор.</param>
    public RequestWindow(RequestEditorViewModel viewModel)
    {
        InitializeComponent();
        this.viewModel = viewModel;
        DataContext = viewModel;
        viewModel.Saved += () => DialogResult = true;
    }

    /// <summary>Загружает справочники при открытии.</summary><param name = "sender">Окно.</param><param name = "e">Событие.</param>
    private async void Window_Loaded(object sender, RoutedEventArgs e) => await viewModel.LoadCommand.ExecuteAsync();
    /// <summary>Защищает ввод и операцию сохранения от прерывания.</summary><param name = "sender">Окно.</param><param name = "e">Отмена закрытия.</param>
    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (viewModel.WasSaved)
            return;
        if (viewModel.IsBusy)
        {
            e.Cancel = true;
            return;
        }

        if (viewModel.IsDirty)
            e.Cancel = MessageBox.Show(this, "Закрыть карточку без сохранения изменений?", "Несохранённые изменения", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes;
    }
}
