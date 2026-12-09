using System.ComponentModel;
using System.Windows;
using ServiceCenterApp.ViewModels;

namespace ServiceCenterApp.Views;
/// <summary>Отдельное окно редактирования; бизнес-операции находятся во ViewModel.</summary>
public partial class EmployeeWindow : Window
{
    private readonly EmployeeEditorViewModel viewModel;
    /// <summary>Связывает окно с редактором.</summary><param name = "viewModel">Редактор.</param>
    public EmployeeWindow(EmployeeEditorViewModel viewModel)
    {
        InitializeComponent();
        this.viewModel = viewModel;
        DataContext = viewModel;
        viewModel.Saved += () => DialogResult = true;
    }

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

    /// <summary>Передаёт пароль только в состояние редактора, без журнала и привязки открытого текста.</summary>
    /// <param name = "sender">Поле пароля.</param><param name = "e">Событие.</param>
    private void Password_Changed(object sender, RoutedEventArgs e)
    {
        if (DataContext is EmployeeEditorViewModel employee)
            employee.NewPassword = ((System.Windows.Controls.PasswordBox)sender).Password;
        if (DataContext is PasswordViewModel password)
        {
            var box = (System.Windows.Controls.PasswordBox)sender;
            if (box.Name == "OldPasswordBox")
                password.OldPassword = box.Password;
            else if (box.Name == "RepeatPasswordBox")
                password.RepeatPassword = box.Password;
            else
                password.NewPassword = box.Password;
        }
    }
}
