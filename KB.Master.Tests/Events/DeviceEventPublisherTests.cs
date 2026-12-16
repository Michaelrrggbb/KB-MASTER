using KB.Master.Core.Events;
using KB.Master.Core.Identity;
using KB.Master.Devices.Events;

namespace KB.Master.Tests.Events;

/// <summary>
/// Проверки издателя событий KB MASTER.
///
/// Здесь проверяем не оборудование и не сервер,
/// а непосредственно механизм передачи событий.
/// </summary>
public class DeviceEventPublisherTests
{
    /// <summary>
    /// Проверяем, что опубликованное событие
    /// действительно доходит до подписчика.
    /// </summary>
    [Fact]
    public void Publish_ShouldDeliverEventToSubscriber()
    {
        // Arrange — подготавливаем тест.
        var publisher = new DeviceEventPublisher();

        var deviceEvent = new DeviceEvent(
            new DeviceId("CNC-001"),
            DeviceEventType.DeviceConnected,
            "Test connection.");

        DeviceEvent? receivedEvent = null;

        // Подписываемся на получение событий.
        publisher.EventPublished += e => receivedEvent = e;

        // Act — выполняем проверяемое действие.
        publisher.Publish(deviceEvent);

        // Assert — проверяем результат.
        Assert.NotNull(receivedEvent);

        // Полученное событие должно быть тем же объектом,
        // который мы передали издателю.
        Assert.Same(deviceEvent, receivedEvent);
    }

    /// <summary>
    /// Проверяем, что событие получают все подписчики,
    /// а не только первый из них.
    /// </summary>
    [Fact]
    public void Publish_ShouldDeliverEventToAllSubscribers()
    {
        // Arrange.
        var publisher = new DeviceEventPublisher();

        int firstSubscriberCalls = 0;
        int secondSubscriberCalls = 0;

        publisher.EventPublished += _ => firstSubscriberCalls++;
        publisher.EventPublished += _ => secondSubscriberCalls++;

        var deviceEvent = new DeviceEvent(
            new DeviceId("CNC-001"),
            DeviceEventType.DeviceDisconnected,
            "Connection lost.");

        // Act.
        publisher.Publish(deviceEvent);

        // Assert.
        Assert.Equal(1, firstSubscriberCalls);
        Assert.Equal(1, secondSubscriberCalls);
    }

    /// <summary>
    /// Проверяем, что публикация не вызывает ошибку,
    /// если на событие ещё никто не подписался.
    /// </summary>
    [Fact]
    public void Publish_ShouldWorkWithoutSubscribers()
    {
        // Arrange.
        var publisher = new DeviceEventPublisher();

        var deviceEvent = new DeviceEvent(
            new DeviceId("CNC-001"),
            DeviceEventType.DeviceConnected,
            "Connection established.");

        // Act и Assert.
        // Исключение возникать не должно.
        publisher.Publish(deviceEvent);
    }

    /// <summary>
    /// Проверяем защиту от передачи null
    /// вместо объекта события.
    /// </summary>
    [Fact]
    public void Publish_ShouldThrow_WhenEventIsNull()
    {
        // Arrange.
        var publisher = new DeviceEventPublisher();

        // Act и Assert.
        Assert.Throws<ArgumentNullException>(
            () => publisher.Publish(null!));
    }
}