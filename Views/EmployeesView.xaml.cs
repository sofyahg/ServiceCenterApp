using System.Windows.Controls;
using ServiceCenterApp.ViewModels;

namespace ServiceCenterApp.Views;
/// <summary>Представление раздела с привязками MVVM.</summary>
public partial class EmployeesView : UserControl
{
    /// <summary>Создаёт представление.</summary>
    public EmployeesView() => InitializeComponent();
    /// <summary>Открывает выбранную карточку двойным щелчком.</summary><param name = "sender">Таблица.</param><param name = "e">Событие.</param>
    private void Row_DoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (DataContext is EmployeesViewModel vm)
            vm.EditCommand.Execute(null);
    }
}
