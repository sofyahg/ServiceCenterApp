using System.Globalization;
using System.Text;

namespace ServiceCenterApp.Models;
/// <summary>Формирует CSV с экранированием разделителей и формул табличных редакторов.</summary>
public static class CsvReport
{
    /// <summary>Защищает одну ячейку.</summary><param name = "value">Текст.</param>
    public static string Cell(string value)
    {
        string trimmed = value.TrimStart();
        if (trimmed.Length > 0 && "=+-@".Contains(trimmed[0]))
            value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    /// <summary>Формирует отчёт по доступным заявкам.</summary><param name = "items">Строки.</param>
    public static string Create(IEnumerable<RepairRequest> items)
    {
        var result = new StringBuilder("Номер;Дата приёма;Клиент;Телефон;Устройство;Мастер;Статус;Предварительная стоимость;Итоговая стоимость\r\n");
        foreach (var x in items)
            result.AppendLine(string.Join(";", new[] { x.Number, x.CreatedAt.ToString("dd.MM.yyyy HH:mm"), x.ClientName, x.ClientPhone, x.DeviceName, x.MasterName, x.StatusName, x.EstimatedCost?.ToString("0.00", CultureInfo.InvariantCulture) ?? "", x.FinalCost?.ToString("0.00", CultureInfo.InvariantCulture) ?? "" }.Select(Cell)));
        return result.ToString();
    }
}
