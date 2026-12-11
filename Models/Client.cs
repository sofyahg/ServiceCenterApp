namespace ServiceCenterApp.Models;
/// <summary>Сохранённая карточка клиента сервисного центра.</summary>
/// <param name = "Id">Номер клиента в SQL Server; 0 для новой карточки.</param>
/// <param name = "FullName">Фамилия, имя и отчество.</param>
/// <param name = "Phone">Контактный телефон.</param>
public sealed record Client(int Id, string FullName, string Phone)
{
    public string Display => $"{FullName} · {Phone} (№ {Id})";
}
