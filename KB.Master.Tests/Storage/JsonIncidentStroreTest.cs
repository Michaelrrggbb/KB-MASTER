using KB.Master.Core.Events;
using KB.Master.Core.Identity;
using KB.Master.Server.Storage;

namespace KB.Master.Tests.Storage;

public sealed class JsonIncidentStoreTests
{
    // Проверяем, что событие записывается в JSONL
    // и после чтения восстанавливается без потери данных.
    [Fact]
    public async Task AppendAndRead_ShouldPreserveEventData()
    {
        // Создаём временную папку для теста.
        string directory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        string filePath = Path.Combine(directory, "events.jsonl");

        try
        {
            var store = new JsonIncidentStore(filePath);

            var originalEvent = new DeviceEvent(
                new DeviceId("CNC-001"),
                DeviceEventType.DeviceDisconnected,
                "Connection lost");

            // Записываем событие.
            await store.AppendAsync(originalEvent);

            // Читаем историю обратно.
            IReadOnlyList<DeviceEvent> events =
                await store.ReadAllAsync();

            // Проверяем количество и содержимое.
            Assert.Single(events);

            Assert.Equal(originalEvent.EventId, events[0].EventId);
            Assert.Equal(originalEvent.DeviceId, events[0].DeviceId);
            Assert.Equal(originalEvent.Type, events[0].Type);
            Assert.Equal(originalEvent.OccurredAt, events[0].OccurredAt);
            Assert.Equal(originalEvent.Message, events[0].Message);
        }
        finally
        {
            // Удаляем временные файлы после теста.
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    // Несуществующий файл истории должен давать пустой результат,
    // а не приводить к ошибке.
    [Fact]
    public async Task ReadAll_ShouldReturnEmpty_WhenFileDoesNotExist()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        string filePath = Path.Combine(directory, "events.jsonl");

        try
        {
            var store = new JsonIncidentStore(filePath);

            IReadOnlyList<DeviceEvent> events =
                await store.ReadAllAsync();

            Assert.Empty(events);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    // Проверяем, что несколько событий сохраняются
    // в правильном порядке.
    [Fact]
    public async Task AppendAsync_ShouldPreserveEventOrder()
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            Guid.NewGuid().ToString());

        string filePath = Path.Combine(directory, "events.jsonl");

        try
        {
            var store = new JsonIncidentStore(filePath);

            var firstEvent = new DeviceEvent(
                new DeviceId("CNC-001"),
                DeviceEventType.DeviceConnected,
                "Connected");

            var secondEvent = new DeviceEvent(
                new DeviceId("CNC-001"),
                DeviceEventType.DeviceDisconnected,
                "Disconnected");

            await store.AppendAsync(firstEvent);
            await store.AppendAsync(secondEvent);

            IReadOnlyList<DeviceEvent> events =
                await store.ReadAllAsync();

            Assert.Equal(2, events.Count);
            Assert.Equal(firstEvent.EventId, events[0].EventId);
            Assert.Equal(secondEvent.EventId, events[1].EventId);
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}