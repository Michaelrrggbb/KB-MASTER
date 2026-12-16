using KB.Master.Core.Events;
using KB.Master.Server.Storage;

namespace KB.Master.Tests;

/// <summary>
/// Проверки постоянного хранения системных событий.
/// </summary>
public sealed class JsonSystemIncidentStoreTests
{
    private readonly string _testDirectory;

    public JsonSystemIncidentStoreTests()
    {
        // Для каждого тестового экземпляра создаём
        // отдельную временную папку.
        _testDirectory = Path.Combine(
            Path.GetTempPath(),
            "KB-MASTER-Tests",
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_testDirectory);
    }

    /// <summary>
    /// Проверяем, что событие действительно записывается
    /// в JSONL-файл.
    /// </summary>
    [Fact]
    public async Task AppendAsync_Should_Write_Event_To_File()
    {
        string filePath = Path.Combine(
            _testDirectory,
            "system-incidents.jsonl");

        var store = new JsonSystemIncidentStore(filePath);

        var systemEvent = new SystemEvent(
            "TestSubsystem",
            SystemEventType.Error,
            "Test error");

        await store.AppendAsync(systemEvent);

        Assert.True(File.Exists(filePath));

        string content = await File.ReadAllTextAsync(filePath);

        Assert.Contains(systemEvent.EventId.ToString(), content);
        Assert.Contains("TestSubsystem", content);
        Assert.Contains("Test error", content);
    }

    /// <summary>
    /// Проверяем чтение события с сохранением
    /// первоначального идентификатора и времени.
    /// </summary>
    [Fact]
    public async Task ReadAllAsync_Should_Preserve_Event_Data()
    {
        string filePath = Path.Combine(
            _testDirectory,
            "system-incidents.jsonl");

        var store = new JsonSystemIncidentStore(filePath);

        var originalEvent = new SystemEvent(
            "ConfigurationStorage",
            SystemEventType.Warning,
            "Configuration file warning");

        await store.AppendAsync(originalEvent);

        IReadOnlyList<SystemEvent> events =
            await store.ReadAllAsync();

        SystemEvent restoredEvent = Assert.Single(events);

        Assert.Equal(originalEvent.EventId, restoredEvent.EventId);
        Assert.Equal(originalEvent.Source, restoredEvent.Source);
        Assert.Equal(originalEvent.Type, restoredEvent.Type);
        Assert.Equal(originalEvent.OccurredAt, restoredEvent.OccurredAt);
        Assert.Equal(originalEvent.Message, restoredEvent.Message);
    }

    /// <summary>
    /// Если журнал ещё не создан,
    /// хранилище должно вернуть пустой список.
    /// </summary>
    [Fact]
    public async Task ReadAllAsync_Should_Return_Empty_List_When_File_Does_Not_Exist()
    {
        string filePath = Path.Combine(
            _testDirectory,
            "missing.jsonl");

        var store = new JsonSystemIncidentStore(filePath);

        IReadOnlyList<SystemEvent> events =
            await store.ReadAllAsync();

        Assert.Empty(events);
    }
    /// <summary>
    /// Проверяем последовательную запись нескольких событий.
    /// </summary>
    [Fact]
    public async Task AppendAsync_Should_Preserve_Order_Of_Multiple_Events()
    {
        string filePath = Path.Combine(
            _testDirectory,
            "multiple-events.jsonl");

        var store = new JsonSystemIncidentStore(filePath);

        var firstEvent = new SystemEvent(
            "Server",
            SystemEventType.Information,
            "Server started");

        var secondEvent = new SystemEvent(
            "Configuration",
            SystemEventType.Warning,
            "Configuration warning");

        var thirdEvent = new SystemEvent(
            "Storage",
            SystemEventType.Error,
            "Storage error");

        await store.AppendAsync(firstEvent);
        await store.AppendAsync(secondEvent);
        await store.AppendAsync(thirdEvent);

        IReadOnlyList<SystemEvent> events =
            await store.ReadAllAsync();

        Assert.Equal(3, events.Count);

        Assert.Equal(firstEvent.EventId, events[0].EventId);
        Assert.Equal(secondEvent.EventId, events[1].EventId);
        Assert.Equal(thirdEvent.EventId, events[2].EventId);

        Assert.Equal(
            3,
            events.Select(item => item.EventId).Distinct().Count());
    }








































}