using ServiceCenterApp.Models;
using Xunit;

namespace ServiceCenterApp.Tests;
/// <summary>Проверяет правила ввода независимо от WPF и SQL Server.</summary>
public sealed class ClientValidatorTests
{
    /// <summary>Имя из пробелов не принимается.</summary>
    [Fact]
    public void EmptyNameIsRejected() => Assert.NotEmpty(ClientValidator.NameError("  "));
    /// <summary>Имя не превышает ограничение SQL-поля.</summary>
    [Fact]
    public void TooLongNameIsRejected() => Assert.NotEmpty(ClientValidator.NameError(new string ('А', 151)));
    /// <summary>Допустимые форматы телефона не ограничены одним шаблоном.</summary>
    /// <param name = "phone">Пример телефона.</param>
    [Theory]
    [InlineData("+7 (900) 000-00-00")]
    [InlineData("12345")]
    [InlineData("+1 202 555 0100")]
    public void FormattedPhoneIsAccepted(string phone) => Assert.Empty(ClientValidator.PhoneError(phone));
    /// <summary>Некорректные телефоны отклоняются.</summary>
    /// <param name = "phone">Некорректный пример.</param>
    [Theory]
    [InlineData("")]
    [InlineData("1234")]
    [InlineData("1234567890123456")]
    [InlineData("abc123456")]
    [InlineData("12345; DROP TABLE Clients")]
    public void InvalidPhoneIsRejected(string phone) => Assert.NotEmpty(ClientValidator.PhoneError(phone));
    /// <summary>Перед сохранением убираются крайние пробелы.</summary>
    [Fact]
    public void ValuesAreTrimmed()
    {
        Client result = ClientValidator.Normalize(new Client(0, "  Учебный клиент  ", " 12345 "));
        Assert.Equal("Учебный клиент", result.FullName);
        Assert.Equal("12345", result.Phone);
    }
}
