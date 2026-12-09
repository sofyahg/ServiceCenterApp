using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using ServiceCenterApp.ViewModels;

namespace ServiceCenterApp.Views;
/// <summary>Представление входа. Пароль не выводится в текстовые поля и журнал.</summary>
public partial class LoginWindow : Window
{
    private readonly LoginViewModel viewModel;
    public bool ForceClose { get; set; }

    /// <summary>Связывает представление со входом.</summary><param name = "viewModel">Модель входа.</param>
    public LoginWindow(LoginViewModel viewModel)
    {
        InitializeComponent();
        this.viewModel = viewModel;
        DataContext = viewModel;
        viewModel.ClearPasswords += () =>
        {
            PasswordField.Clear();
            RepeatField.Clear();
        };
    }

    /// <summary>Определяет режим первого запуска.</summary><param name = "sender">Окно.</param><param name = "e">Событие.</param>
    private async void Window_Loaded(object sender, RoutedEventArgs e) => await viewModel.InitializeCommand.ExecuteAsync();
    /// <summary>Передаёт введённый секрет в память формы.</summary><param name = "sender">PasswordBox.</param><param name = "e">Событие.</param>
    private void Password_Changed(object sender, RoutedEventArgs e)
    {
        if (DataContext is LoginViewModel vm)
        {
            if (sender == PasswordField)
                vm.Password = ((PasswordBox)sender).Password;
            else
                vm.RepeatPassword = ((PasswordBox)sender).Password;
        }
    }

    /// <summary>Не прерывает незавершённый вход.</summary><param name = "sender">Окно.</param><param name = "e">Отмена.</param>
    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!ForceClose && viewModel.IsBusy && !viewModel.IsAuthenticated)
            e.Cancel = true;
    }
}
