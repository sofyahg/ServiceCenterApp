using ServiceCenterApp.Models;
using ServiceCenterApp.Services;
using ServiceCenterApp.ViewModels;
using Xunit;

namespace ServiceCenterApp.Tests;

/// <summary>Проверки стартового экрана, навигации и сохранения ввода между экранами.</summary>
public sealed class NavigationTests
{
    /// <summary>Сводка использует реальные карточки и сортирует последние по номеру.</summary>
    [Fact]
    public async Task DashboardShowsRealTotalAndFourNewestCards()
    {
        var fixture = new Fixture();
        await fixture.Main.HomeCommand.ExecuteAsync();
        Assert.Equal(6, fixture.Home.TotalClients);
        Assert.Equal(new[] { 6, 5, 4, 3 }, fixture.Home.RecentClients.Select(x => x.Id));
        Assert.False(fixture.Home.IsBusy);
    }

    /// <summary>Подпись количества корректна по-русски.</summary><param name="count">Количество.</param><param name="expected">Ожидаемая подпись.</param>
    [Theory]
    [InlineData(1, "карточка в базе")]
    [InlineData(2, "карточки в базе")]
    [InlineData(5, "карточек в базе")]
    [InlineData(11, "карточек в базе")]
    [InlineData(21, "карточка в базе")]
    public async Task CountLabelUsesCorrectPlural(int count, string expected)
    {
        var fixture = new Fixture(count);
        await fixture.Main.HomeCommand.ExecuteAsync();
        Assert.Equal(expected, fixture.Home.ClientCountLabel);
    }

    /// <summary>Кнопка новой карточки действительно открывает редактор.</summary>
    [Fact]
    public async Task NewClientFromHomeOpensCleanEditor()
    {
        var fixture = new Fixture();
        await fixture.Main.NewClientCommand.ExecuteAsync();
        Assert.True(fixture.Main.IsClients);
        Assert.Empty(fixture.Clients.FullName);
        Assert.False(fixture.Clients.SaveCommand.CanExecute(null));
    }

    /// <summary>Стартовая форма не показывает ошибки до ввода.</summary>
    [Fact]
    public void CleanFormHasNoPrematureRedErrors()
    {
        var fixture = new Fixture();
        Assert.True(fixture.Clients.HasErrors);
        Assert.Empty(fixture.Clients.DisplayNameError);
        Assert.Empty(fixture.Clients.DisplayPhoneError);
        Assert.Empty(fixture.Clients.GetErrors(nameof(ClientsViewModel.Phone)).Cast<string>());
    }

    /// <summary>Ошибочный ввод показывает подсказку сразу.</summary>
    [Fact]
    public void InvalidPhoneAfterTypingShowsError()
    {
        var fixture = new Fixture();
        fixture.Clients.Phone = "буквы";
        Assert.NotEmpty(fixture.Clients.DisplayPhoneError);
        Assert.False(fixture.Clients.SaveCommand.CanExecute(null));
    }

    /// <summary>Отказ от отмены ввода оставляет пользователя на том же экране.</summary>
    [Fact]
    public async Task RefusingNavigationKeepsCardAndActivePage()
    {
        var fixture = new Fixture();
        await fixture.Main.ClientsCommand.ExecuteAsync();
        fixture.Clients.FullName = "Не терять ввод";
        fixture.Interaction.AllowDiscard = false;
        await fixture.Main.HomeCommand.ExecuteAsync();
        Assert.True(fixture.Main.IsClients);
        Assert.Equal("Не терять ввод", fixture.Clients.FullName);
        Assert.True(fixture.Clients.IsDirty);
    }

    /// <summary>Подтверждённая навигация отменяет ввод и открывает рабочий стол.</summary>
    [Fact]
    public async Task AcceptedNavigationDiscardsOnlyUnsavedChanges()
    {
        var fixture = new Fixture();
        await fixture.Main.ClientsCommand.ExecuteAsync();
        fixture.Clients.SelectedClient = fixture.Clients.Clients[0];
        fixture.Clients.Phone = "9876543";
        await fixture.Main.HomeCommand.ExecuteAsync();
        Assert.True(fixture.Main.IsHome);
        Assert.False(fixture.Clients.IsDirty);
        Assert.Equal("12345", fixture.Clients.Phone);
    }

    /// <summary>Карточка со стартового экрана открывается даже после использования поиска.</summary>
    [Fact]
    public async Task RecentCardOpensAfterEarlierSearch()
    {
        var fixture = new Fixture();
        await fixture.Main.ClientsCommand.ExecuteAsync();
        fixture.Clients.SearchText = "не найдено";
        await fixture.Clients.LoadCommand.ExecuteAsync();
        await fixture.Main.HomeCommand.ExecuteAsync();
        fixture.Home.SelectedClient = fixture.Home.RecentClients[0];
        await fixture.Main.OpenRecentCommand.ExecuteAsync();
        Assert.True(fixture.Main.IsClients);
        Assert.Equal(6, fixture.Clients.SelectedClient?.Id);
        Assert.Empty(fixture.Clients.SearchText);
    }

    /// <summary>Счётчик обновляется при возвращении после добавления.</summary>
    [Fact]
    public async Task DashboardRefreshesAfterSave()
    {
        var fixture = new Fixture();
        await fixture.Main.NewClientCommand.ExecuteAsync();
        fixture.Clients.FullName = "Новый клиент";
        fixture.Clients.Phone = "123456";
        await fixture.Clients.SaveCommand.ExecuteAsync();
        await fixture.Main.HomeCommand.ExecuteAsync();
        Assert.Equal(7, fixture.Home.TotalClients);
        Assert.Equal(7, fixture.Home.RecentClients[0].Id);
    }

    /// <summary>Ошибка загрузки видна оболочке, команды остаются доступны для повтора.</summary>
    [Fact]
    public async Task FailedDashboardLoadCanBeRetried()
    {
        var fixture = new Fixture();
        fixture.Service.FailLoad = true;
        await fixture.Main.HomeCommand.ExecuteAsync();
        Assert.True(fixture.Main.IsError);
        Assert.True(fixture.Main.RefreshCommand.CanExecute(null));
        fixture.Service.FailLoad = false;
        await fixture.Main.RefreshCommand.ExecuteAsync();
        Assert.False(fixture.Main.IsError);
        Assert.Equal(6, fixture.Home.TotalClients);
    }

    /// <summary>Общий набор изолированных зависимостей для сценария навигации.</summary>
    private sealed class Fixture
    {
        public MemoryService Service { get; }
        public Interaction Interaction { get; } = new();
        public ClientsViewModel Clients { get; }
        public DashboardViewModel Home { get; }
        public MainViewModel Main { get; }

        /// <summary>Создаёт модели без SQL и окон.</summary><param name="count">Количество исходных карточек.</param>
        public Fixture(int count = 6)
        {
            Service = new MemoryService(count);
            var logger = new Logger();
            Clients = new ClientsViewModel(Service, Interaction, logger);
            Home = new DashboardViewModel(Service, logger);
            Main = new MainViewModel(Clients, Home, logger);
        }
    }

    /// <summary>Хранилище для тестов навигации.</summary>
    private sealed class MemoryService : IClientService
    {
        private readonly List<Client> items;
        public bool FailLoad { get; set; }

        /// <summary>Заполняет учебные карточки в памяти.</summary><param name="count">Количество.</param>
        public MemoryService(int count) => items = Enumerable.Range(1, count).Select(i => new Client(i, $"Клиент {i}", "12345")).ToList();

        /// <summary>Возвращает найденные карточки.</summary><param name="search">Поиск.</param>
        public Task<IReadOnlyList<Client>> GetClientsAsync(string search)
        {
            if (FailLoad) throw new InvalidOperationException("Тестовая ошибка");
            return Task.FromResult<IReadOnlyList<Client>>(items.Where(c => c.FullName.Contains(search)).ToArray());
        }

        /// <summary>Добавляет карточку.</summary><param name="client">Карточка.</param>
        public Task<Client> SaveClientAsync(Client client)
        {
            client = client with { Id = items.Max(c => c.Id) + 1 };
            items.Add(client);
            return Task.FromResult(client);
        }
    }

    /// <summary>Подмена подтверждений пользователя.</summary>
    private sealed class Interaction : IUserInteraction
    {
        public bool AllowDiscard { get; set; } = true;
        /// <summary>Возвращает выбранный тестом ответ.</summary>
        public bool ConfirmDiscardChanges() => AllowDiscard;
        /// <summary>В тесте окно не открывается.</summary>
        public void ShowAbout() { }
    }

    /// <summary>Журнал без записи на диск.</summary>
    private sealed class Logger : IErrorLogger
    {
        /// <summary>Принимает тестовую ошибку.</summary><param name="exception">Ошибка.</param>
        public void Log(Exception exception) { }
    }
}
