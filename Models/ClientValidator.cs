namespace ServiceCenterApp.Models;
/// <summary>Единые правила проверки карточки клиента для интерфейса и службы сохранения.</summary>
public static class ClientValidator
{
    /// <summary>Проверяет Ф. И. О.</summary>
    /// <param name = "name">Введённое имя.</param>
    /// <returns>Сообщение об ошибке или пустая строка.</returns>
    public static string NameError(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Укажите Ф. И. О. клиента.";
        return name.Trim().Length > 150 ? "Ф. И. О.: не более 150 символов." : "";
    }

    /// <summary>Проверяет телефон без требования конкретного национального формата.</summary>
    /// <param name = "phone">Введённый телефон.</param>
    /// <returns>Сообщение об ошибке или пустая строка.</returns>
    public static string PhoneError(string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return "Укажите телефон клиента.";
        phone = phone.Trim();
        if (phone.Length > 30)
            return "Телефон: не более 30 символов.";
        if (phone.Any(c => !(c is >= '0' and <= '9') && !"+()- ".Contains(c)))
            return "Телефон может содержать цифры, пробелы, +, -, ( и ).";
        int digits = phone.Count(c => c is >= '0' and <= '9');
        return digits is < 5 or > 15 ? "Телефон должен содержать от 5 до 15 цифр." : "";
    }

    /// <summary>Проверяет и нормализует значения перед записью.</summary>
    /// <param name = "client">Карточка клиента.</param>
    /// <returns>Карточка без пробелов по краям.</returns>
    public static Client Normalize(Client client)
    {
        string error = NameError(client.FullName);
        if (error.Length == 0)
            error = PhoneError(client.Phone);
        if (error.Length > 0)
            throw new ArgumentException(error);
        if (client.Id < 0)
            throw new ArgumentException("Некорректный номер клиента.");
        return client with
        {
            FullName = client.FullName.Trim(),
            Phone = client.Phone.Trim()
        };
    }
}
