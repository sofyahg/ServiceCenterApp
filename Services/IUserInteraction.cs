namespace ServiceCenterApp.Services;

/// <summary>Диалоги, которые ViewModel запрашивает без зависимости от WPF.</summary>
public interface IUserInteraction
{
    /// <summary>Запрашивает отказ от несохранённых изменений.</summary>
    bool ConfirmDiscardChanges();

    /// <summary>Открывает сведения о курсовом проекте.</summary>
    void ShowAbout();
}
