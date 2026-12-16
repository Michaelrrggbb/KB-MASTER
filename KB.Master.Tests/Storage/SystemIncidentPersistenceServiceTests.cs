using KB.Master.Core.Events;
using KB.Master.Devices;
using KB.Master.Server.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace KB.Master.Tests;

/// <summary>
/// Интеграционные проверки фонового сохранения
/// системных событий KB MASTER.
/// </summary>
public sealed class SystemIncidentPersistenceServiceTests
{
    [Fact]
    public async Task Published_Event_Should_Be_Saved_When_Service_Stops()
    {
        // Создаём временное хранилище.
        string directory = Path.Combine(
            Path.GetTempPath(),
            "KB-MASTER-Tests",
            Guid.NewGuid().ToString("N"));

        string filePath = Path.Combine(
            directory,
            "system-incidents.jsonl");

        var store = new JsonSystemIncidentStore(filePath);

        // Создаём издателя системных событий.
        var publisher = new SystemEventPublisher();

        // Создаём фоновую службу.
        var service = new SystemIncidentPersistenceService(
            publisher,
            store,
            NullLogger<SystemIncidentPersistenceService>.Instance);

        // Запускаем обработку очереди.
        await service.StartAsync(CancellationToken.None);

        // Публикуем событие через обычный механизм приложения.
        var originalEvent = new SystemEvent(
            "IntegrationTest",
            SystemEventType.Error,
            "Integration test event");

        publisher.Publish(originalEvent);

        // Останавливаем службу.
        // Она должна обработать оставшиеся события очереди.
        await service.StopAsync(CancellationToken.None);

        // Проверяем содержимое постоянного хранилища.
        IReadOnlyList<SystemEvent> events =
            await store.ReadAllAsync();

        SystemEvent savedEvent = Assert.Single(events);

        Assert.Equal(originalEvent.EventId, savedEvent.EventId);
        Assert.Equal(originalEvent.Source, savedEvent.Source);
        Assert.Equal(originalEvent.Type, savedEvent.Type);
        Assert.Equal(originalEvent.OccurredAt, savedEvent.OccurredAt);
        Assert.Equal(originalEvent.Message, savedEvent.Message);
    }
}