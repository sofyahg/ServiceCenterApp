using System.Windows;
using ServiceCenterApp.Views;

namespace ServiceCenterApp.Services;

/// <summary>Реализация диалогов WPF, вынесенная из ViewModel.</summary>
public sealed class WpfUserInteraction : IUserInteraction
{
    /// <summary>Запрашивает подтверждение отказа от несохранённой карточки.</summary>
    public bool ConfirmDiscardChanges() => MessageBox.Show(Application.Current.MainWindow,
        "Отменить несохранённые изменения карточки клиента?", "Несохранённые изменения",
        MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    /// <summary>Открывает модальное окно сведений.</summary>
    public void ShowAbout() => new AboutWindow { Owner = Application.Current.MainWindow }.ShowDialog();
}
