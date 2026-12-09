using ServiceCenterApp.Models;
using ServiceCenterApp.ViewModels;
using Xunit;

namespace ServiceCenterApp.Tests;
/// <summary>Проверяет правила ремонта, безопасность паролей и подготовку отчётов.</summary>
public sealed class WorkflowSecurityTests
{
    private static readonly AuthenticatedUser Admin = new(1, "admin", "Администратор", UserRole.Administrator, Guid.NewGuid());
    private static readonly AuthenticatedUser Master = new(2, "master", "Мастер", UserRole.Master, Guid.NewGuid());
    /// <summary>Статус нельзя перескочить от приёма к выдаче.</summary>
    [Fact]
    public void CannotSkipWorkflow() => Assert.Throws<ArgumentException>(() => WorkflowRules.ValidateRequest(Admin, Request(RepairStatus.New), Edit(RepairStatus.Closed)));
    /// <summary>Новая заявка создаётся только приёмщиком или администратором.</summary>
    [Fact]
    public void MasterCannotCreateRequest() => Assert.Throws<UnauthorizedAccessException>(() => WorkflowRules.ValidateRequest(Master, null, Edit(RepairStatus.New)));
    /// <summary>Мастер не изменяет чужую заявку.</summary>
    [Fact]
    public void MasterCannotEditOthersRequest() => Assert.Throws<UnauthorizedAccessException>(() => WorkflowRules.ValidateRequest(Master, Request(RepairStatus.New)with { MasterId = 99 }, Edit(RepairStatus.Diagnosis)with { MasterId = 99 }));
    /// <summary>Диагностика обязательна перед ремонтом.</summary>
    [Fact]
    public void DiagnosisRequiredBeforeRepair() => Assert.Throws<ArgumentException>(() => WorkflowRules.ValidateRequest(Admin, Request(RepairStatus.Diagnosis), Edit(RepairStatus.Repair)with { Diagnosis = "" }));
    /// <summary>Итоговая стоимость обязательна перед готовностью.</summary>
    [Fact]
    public void FinalCostRequiredBeforeReady() => Assert.Throws<ArgumentException>(() => WorkflowRules.ValidateRequest(Admin, Request(RepairStatus.Repair), Edit(RepairStatus.Ready)with { FinalCost = null }));
    /// <summary>Бесплатный ремонт допускается.</summary>
    [Fact]
    public void FreeRepairCanBecomeReady() => WorkflowRules.ValidateRequest(Admin, Request(RepairStatus.Repair), Edit(RepairStatus.Ready)with { FinalCost = 0 });
    /// <summary>Готовое устройство выдаёт приёмщик, а не мастер.</summary>
    [Fact]
    public void MasterCannotIssueDevice() => Assert.Throws<UnauthorizedAccessException>(() => WorkflowRules.ValidateRequest(Master, Request(RepairStatus.Ready), Edit(RepairStatus.Closed)));
    /// <summary>Мастер не переназначает исполнителя.</summary>
    [Fact]
    public void MasterCannotReassign() => Assert.Throws<UnauthorizedAccessException>(() => WorkflowRules.ValidateRequest(Master, Request(RepairStatus.New), Edit(RepairStatus.Diagnosis)with { MasterId = 3 }));
    /// <summary>Завершённое обращение неизменяемо.</summary>
    [Theory]
    [InlineData(RepairStatus.Closed)]
    [InlineData(RepairStatus.Cancelled)]
    public void TerminalRequestCannotBeEdited(RepairStatus status) => Assert.Throws<ArgumentException>(() => WorkflowRules.ValidateRequest(Admin, Request(status), Edit(status)));
    /// <summary>Суммы проверяются до обращения к базе.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(1.001)]
    [InlineData(10000000000)]
    public void InvalidMoneyRejected(double value) => Assert.Throws<ArgumentException>(() => WorkflowRules.CheckCost((decimal)value));
    /// <summary>Оба привычных десятичных разделителя допустимы.</summary>
    [Theory]
    [InlineData("1500,50")]
    [InlineData("1500.50")]
    public void CostParserAcceptsBothSeparators(string text) => Assert.Equal(1500.50m, RequestEditorViewModel.ParseCost(text));
    /// <summary>Одинаковые пароли имеют разные соли и хеши.</summary>
    [Fact]
    public void PasswordHashesAreSaltedAndVerified()
    {
        var a = PasswordHasher.Hash("ExamplePassword123");
        var b = PasswordHasher.Hash("ExamplePassword123");
        Assert.False(a.Salt.SequenceEqual(b.Salt));
        Assert.False(a.Hash.SequenceEqual(b.Hash));
        Assert.True(PasswordHasher.Verify("ExamplePassword123", a));
        Assert.False(PasswordHasher.Verify("WrongPassword123", a));
    }

    /// <summary>Слабый новый пароль не принимается.</summary>
    [Theory]
    [InlineData("short1")]
    [InlineData("onlyletterspassword")]
    [InlineData("123456789012")]
    public void WeakPasswordRejected(string password) => Assert.Throws<ArgumentException>(() => PasswordHasher.Hash(password));
    /// <summary>Логин приводится к единому регистру.</summary>
    [Fact]
    public void LoginIsNormalized() => Assert.Equal("operator.1", PasswordHasher.NormalizeLogin(" Operator.1 "));
    /// <summary>Ячейки, похожие на формулы, выгружаются как текст.</summary>
    [Theory]
    [InlineData("=1+1")]
    [InlineData(" +12345")]
    [InlineData("@SUM(1)")]
    public void CsvPreventsFormulaInterpretation(string text) => Assert.StartsWith("\"'", CsvReport.Cell(text));
    /// <summary>Кавычки и разделители корректно экранируются.</summary>
    [Fact]
    public void CsvQuotesCells() => Assert.Equal("\"имя; \"\"текст\"\"\"", CsvReport.Cell("имя; \"текст\""));
    /// <summary>Исходная заявка для теста.</summary><param name = "status">Статус.</param>
    private static RepairRequest Request(RepairStatus status) => new(1, 1, 2, 1, "Клиент", "12345", "Ноутбук", "", "Мастер", status, "Не включается", "Диагностика", "Ремонт", 100, 100, DateTime.UtcNow, null, [1]);
    /// <summary>Изменения для теста.</summary><param name = "status">Статус.</param>
    private static RequestEdit Edit(RepairStatus status) => new(1, 1, 2, status, "Не включается", "Диагностика", "Ремонт", 100, 100, [1]);
}
