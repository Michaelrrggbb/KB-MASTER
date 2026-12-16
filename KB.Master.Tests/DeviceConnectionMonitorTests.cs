using KB.Master.Core.Devices;
using KB.Master.Core.Events;
using KB.Master.Core.Identity;
using KB.Master.Devices;
using KB.Master.Devices.Monitoring;
namespace KB.Master.Tests;
/// <summary>
/// Тесты монитора соединений оборудования.
///
/// Проверяем:
/// - обнаружение потери связи;
/// - отсутствие ложного отключения;
/// - сохранение рабочего состояния оборудования;
/// - публикацию события отключения только один раз.
/// </summary>
public class DeviceConnectionMonitorTests
{
    /// <summary>
    /// Проверяем, что устройство отключается,
    /// если время с последнего ответа превысило таймаут.
    /// </summary>
    [Fact]
    public void CheckTimeouts_ShouldDisconnectDevice_WhenTimeoutExpired()
    {
        // Arrange — создаём тестовое окружение.
        var registry = new DeviceRegistry();
        var publisher = new TestEventPublisher();
        var monitor = new DeviceConnectionMonitor(
        registry,
        publisher);
        var device = new Device(
        new DeviceId("CNC-001"),
        "Test CNC");
        // Фиксируем время последнего ответа.
        var lastSeen = new DateTimeOffset(
        2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
        device.MarkSeen(lastSeen);
        registry.Register(device);
        // Act — проверяем через 6 секунд.
        // Допустимое время ожидания составляет 5 секунд.
        int disconnectedCount = monitor.CheckTimeouts(
        lastSeen.AddSeconds(6),
        TimeSpan.FromSeconds(5));
        // Assert — проверяем результат.
        Assert.Equal(1, disconnectedCount);
        Assert.Equal(
        DeviceConnectionState.Disconnected,
        device.ConnectionState);
        // Проверяем, что опубликовано событие отключения.
        Assert.Single(publisher.PublishedEvents);
        Assert.Equal(
        DeviceEventType.DeviceDisconnected,
        publisher.PublishedEvents[0].Type);
        Assert.Equal(
        new DeviceId("CNC-001"),
        publisher.PublishedEvents[0].DeviceId);
    }
    /// <summary>
    /// Проверяем, что устройство остаётся подключённым,
    /// если таймаут ещё не истёк.
    /// </summary>
    [Fact]
    public void CheckTimeouts_ShouldKeepDeviceConnected_WhenHeartbeatIsFresh()
    {
        // Arrange.
        var registry = new DeviceRegistry();
        var publisher = new TestEventPublisher();
        var monitor = new DeviceConnectionMonitor(
        registry,
        publisher);
        var device = new Device(
        new DeviceId("CNC-001"),
        "Test CNC");
        var lastSeen = new DateTimeOffset(
        2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
        device.MarkSeen(lastSeen);
        registry.Register(device);
        // Act — прошло только 3 секунды.
        int disconnectedCount = monitor.CheckTimeouts(
        lastSeen.AddSeconds(3),
        TimeSpan.FromSeconds(5));
        // Assert.
        Assert.Equal(0, disconnectedCount);
        Assert.Equal(
        DeviceConnectionState.Connected,
        device.ConnectionState);
        // Событий отключения быть не должно.
        Assert.Empty(publisher.PublishedEvents);
    }
    /// <summary>
    /// Проверяем, что потеря связи не изменяет
    /// рабочее состояние оборудования.
    ///
    /// Например, Ready не должен автоматически
    /// превращаться в Fault только из-за обрыва сети.
    /// </summary>
    [Fact]
    public void CheckTimeouts_ShouldNotChangeDeviceWorkingState()
    {
        // Arrange.
        var registry = new DeviceRegistry();
        var publisher = new TestEventPublisher();
        var monitor = new DeviceConnectionMonitor(
        registry,
        publisher);
        var device = new Device(
        new DeviceId("CNC-001"),
        "Test CNC");
        device.UpdateState(DeviceState.Ready);
        var lastSeen = new DateTimeOffset(
        2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
        device.MarkSeen(lastSeen);
        registry.Register(device);
        // Act.
        monitor.CheckTimeouts(
        lastSeen.AddSeconds(6),
        TimeSpan.FromSeconds(5));
        // Assert.
        Assert.Equal(
        DeviceState.Ready,
        device.State);
        Assert.Equal(
        DeviceConnectionState.Disconnected,
        device.ConnectionState);
    }
    /// <summary>
    /// Проверяем, что повторные проверки уже отключённого
    /// устройства не создают дублирующие события.
    ///
    /// Это важно: иначе журнал событий будет заполнен
    /// одинаковыми сообщениями каждую секунду.
    /// </summary>
    [Fact]
    public void CheckTimeouts_ShouldPublishDisconnectEventOnlyOnce()
    {
        // Arrange.
        var registry = new DeviceRegistry();
        var publisher = new TestEventPublisher();
        var monitor = new DeviceConnectionMonitor(
        registry,
        publisher);
        var device = new Device(
        new DeviceId("CNC-001"),
        "Test CNC");
        var lastSeen = new DateTimeOffset(
        2026, 12, 7, 10, 0, 0, TimeSpan.Zero);
        device.MarkSeen(lastSeen);
        registry.Register(device);
        // Act — выполняем три проверки.
        monitor.CheckTimeouts(
        lastSeen.AddSeconds(6),
        TimeSpan.FromSeconds(5));
        monitor.CheckTimeouts(
        lastSeen.AddSeconds(7),
        TimeSpan.FromSeconds(5));
        monitor.CheckTimeouts(
        lastSeen.AddSeconds(8),
        TimeSpan.FromSeconds(5));
        // Assert.
        // Событие отключения должно появиться только один раз.
        Assert.Single(publisher.PublishedEvents);
    }
    /// <summary>
    /// Вспомогательный издатель событий для тестов.
    ///
    /// Он не использует сервер и не пишет в настоящий журнал.
    /// Просто сохраняет опубликованные события в список,
    /// чтобы тесты могли проверить их содержимое.
    /// </summary>
    private sealed class TestEventPublisher : IDeviceEventPublisher
    {
        // Список всех событий, которые получил тестовый издатель.
        public List<DeviceEvent> PublishedEvents { get; } = new();
        // Событие для подписчиков.
        public event Action<DeviceEvent>? EventPublished;
        /// <summary>
        /// Сохраняет событие и уведомляет подписчиков.
        /// </summary>
        public void Publish(DeviceEvent deviceEvent)
        {
            ArgumentNullException.ThrowIfNull(deviceEvent);
            PublishedEvents.Add(deviceEvent);
            EventPublished?.Invoke(deviceEvent);
        }
    }
}