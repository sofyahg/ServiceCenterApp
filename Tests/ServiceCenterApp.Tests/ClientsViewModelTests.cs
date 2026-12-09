using ServiceCenterApp.Models;
using ServiceCenterApp.Services;
using ServiceCenterApp.ViewModels;
using Xunit;

namespace ServiceCenterApp.Tests;
/// <summary>Проверяет работу команд и защиту пользовательского ввода без настоящей базы.</summary>
public sealed class ClientsViewModelTests
{
    /// <summary>Загрузка заполняет список и возвращает доступность интерфейса.</summary>
    [Fact]
    public async Task LoadPopulatesClients()
    {
        var vm = Create(new FakeService());
        await vm.LoadCommand.ExecuteAsync();
        Assert.Single(vm.Clients);
        Assert.False(vm.IsBusy);
        Assert.False(vm.IsError);
    }

    /// <summary>Некорректная форма не может быть сохранена.</summary>
    [Fact]
    public void SaveIsDisabledForInvalidInput()
    {
        var vm = Create(new FakeService());
        vm.FullName = "Клиент";
        vm.Phone = "буквы";
        Assert.True(vm.HasErrors);
        Assert.False(vm.SaveCommand.CanExecute(null));
    }

    /// <summary>Новая карточка получает номер и становится чистой после сохранения.</summary>
    [Fact]
    public async Task SaveCreatesClientAndClearsDirtyFlag()
    {
        var service = new FakeService();
        var vm = Create(service);
        vm.FullName = "Новый клиент";
        vm.Phone = "1234567";
        await vm.SaveCommand.ExecuteAsync();
        Assert.Equal(1, service.SaveCount);
        Assert.Equal(2, vm.SelectedClient?.Id);
        Assert.False(vm.IsDirty);
        Assert.False(vm.SaveCommand.CanExecute(null));
    }

    /// <summary>Редактирование использует номер выбранного клиента, а не создаёт дубликат.</summary>
    [Fact]
    public async Task EditPreservesExistingId()
    {
        var service = new FakeService();
        var vm = Create(service);
        await vm.LoadCommand.ExecuteAsync();
        vm.SelectedClient = vm.Clients[0];
        vm.Phone = "7654321";
        await vm.SaveCommand.ExecuteAsync();
        Assert.Equal(1, service.LastSaved?.Id);
        Assert.Single(service.Items);
    }

    /// <summary>Ошибка SQL не очищает введённые поля.</summary>
    [Fact]
    public async Task FailedSaveKeepsInput()
    {
        var service = new FakeService
        {
            FailSave = true
        };
        var vm = Create(service);
        vm.FullName = "Несохранённый клиент";
        vm.Phone = "12345";
        await vm.SaveCommand.ExecuteAsync();
        Assert.True(vm.IsError);
        Assert.True(vm.IsDirty);
        Assert.False(vm.IsBusy);
        Assert.Equal("Несохранённый клиент", vm.FullName);
    }

    /// <summary>Сбой перечитывания после INSERT не позволяет повторно вставить ту же карточку.</summary>
    [Fact]
    public async Task RefreshFailureAfterSaveDoesNotDuplicateInsert()
    {
        var service = new FakeService
        {
            FailLoad = true
        };
        var vm = Create(service);
        vm.FullName = "Клиент";
        vm.Phone = "12345";
        await vm.SaveCommand.ExecuteAsync();
        await vm.SaveCommand.ExecuteAsync();
        Assert.Equal(1, service.SaveCount);
        Assert.False(vm.IsDirty);
        Assert.True(vm.IsError);
        Assert.Contains("сохранён", vm.StatusMessage);
    }

    /// <summary>Отказ от отмены сохраняет пользовательский ввод.</summary>
    [Fact]
    public void RefusedDiscardKeepsInput()
    {
        var interaction = new FakeInteraction
        {
            AllowDiscard = false
        };
        var vm = Create(new FakeService(), interaction);
        vm.FullName = "Не терять";
        vm.NewCommand.Execute(null);
        Assert.Equal("Не терять", vm.FullName);
        Assert.False(vm.CanClose());
    }

    /// <summary>Подтверждённая отмена восстанавливает сохранённые значения.</summary>
    [Fact]
    public async Task CancelRestoresSavedClient()
    {
        var vm = Create(new FakeService());
        await vm.LoadCommand.ExecuteAsync();
        vm.SelectedClient = vm.Clients[0];
        vm.Phone = "98765";
        vm.CancelCommand.Execute(null);
        Assert.Equal("12345", vm.Phone);
        Assert.False(vm.IsDirty);
        Assert.True(vm.IsListEnabled);
    }

    /// <summary>Ошибка загрузки не уничтожает уже отображаемый список.</summary>
    [Fact]
    public async Task FailedReloadKeepsPreviousList()
    {
        var service = new FakeService();
        var vm = Create(service);
        await vm.LoadCommand.ExecuteAsync();
        service.FailLoad = true;
        await vm.LoadCommand.ExecuteAsync();
        Assert.Single(vm.Clients);
        Assert.True(vm.IsError);
        Assert.False(vm.IsBusy);
    }

    /// <summary>Поиск передаёт условие службе и показывает найденных клиентов.</summary>
    [Fact]
    public async Task SearchUsesCurrentText()
    {
        var service = new FakeService();
        var vm = Create(service);
        vm.SearchText = "не существует";
        await vm.LoadCommand.ExecuteAsync();
        Assert.Equal("не существует", service.LastSearch);
        Assert.Empty(vm.Clients);
        Assert.Contains("не найдены", vm.StatusMessage);
    }

    /// <summary>Повторное нажатие во время запроса не запускает параллельную загрузку.</summary>
    [Fact]
    public async Task BusyStateBlocksDuplicateLoadAndClose()
    {
        var pending = new TaskCompletionSource<IReadOnlyList<Client>>();
        var service = new FakeService
        {
            PendingLoad = pending.Task
        };
        var vm = Create(service);
        Task first = vm.LoadCommand.ExecuteAsync();
        Assert.True(vm.IsBusy);
        Assert.False(vm.CanClose());
        Assert.False(vm.NewCommand.CanExecute(null));
        await vm.LoadCommand.ExecuteAsync();
        Assert.Equal(1, service.LoadCount);
        pending.SetResult(Array.Empty<Client>());
        await first;
        Assert.False(vm.IsBusy);
    }

    /// <summary>Создаёт ViewModel с тестовыми зависимостями.</summary>
    /// <param name = "service">Подмена хранилища.</param><param name = "interaction">Подмена диалогов.</param>
    private static ClientsViewModel Create(FakeService service, FakeInteraction? interaction = null) => new(service, interaction ?? new FakeInteraction(), new FakeLogger());
    /// <summary>Хранилище в памяти для проверки поведения ViewModel.</summary>
    private sealed class FakeService : IClientService
    {
        public List<Client> Items { get; } = [new Client(1, "Первый клиент", "12345")];
        public bool FailLoad { get; set; }
        public bool FailSave { get; set; }
        public int SaveCount { get; private set; }
        public int LoadCount { get; private set; }
        public string LastSearch { get; private set; } = "";
        public Client? LastSaved { get; private set; }
        public Task<IReadOnlyList<Client>>? PendingLoad { get; set; }

        /// <summary>Возвращает найденные карточки либо имитирует сбой.</summary><param name = "search">Поиск.</param>
        public Task<IReadOnlyList<Client>> GetClientsAsync(string search)
        {
            LoadCount++;
            LastSearch = search;
            if (FailLoad)
                throw new InvalidOperationException("Имитируем недоступный сервер.");
            return PendingLoad ?? Task.FromResult<IReadOnlyList<Client>>(Items.Where(x => x.FullName.Contains(search, StringComparison.OrdinalIgnoreCase) || x.Phone.Contains(search)).ToArray());
        }

        /// <summary>Сохраняет карточку в памяти либо имитирует сбой.</summary><param name = "client">Карточка.</param>
        public Task<Client> SaveClientAsync(Client client)
        {
            if (FailSave)
                throw new InvalidOperationException("Имитируем сбой сохранения.");
            client = ClientValidator.Normalize(client);
            SaveCount++;
            client = client with
            {
                Id = client.Id == 0 ? Items.Max(x => x.Id) + 1 : client.Id
            };
            Items.RemoveAll(x => x.Id == client.Id);
            Items.Add(client);
            LastSaved = client;
            return Task.FromResult(client);
        }
    }

    /// <summary>Тестовый ответ пользователя на подтверждение.</summary>
    private sealed class FakeInteraction : IUserInteraction
    {
        public bool AllowDiscard { get; set; } = true;

        /// <summary>Возвращает заданный ответ пользователя.</summary>
        public bool ConfirmDiscardChanges() => AllowDiscard;
        /// <summary>В тестах окно не открывается.</summary>
        public void ShowAbout()
        {
        }
    }

    /// <summary>Журнал-заглушка для изоляции тестов от файлов.</summary>
    private sealed class FakeLogger : IErrorLogger
    {
        /// <summary>Игнорирует тестовую ошибку.</summary><param name = "exception">Ошибка.</param>
        public void Log(Exception exception)
        {
        }
    }
}
