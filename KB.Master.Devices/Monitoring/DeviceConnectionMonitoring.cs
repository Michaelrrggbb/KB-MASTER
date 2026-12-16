using KB.Master.Core.Devices;
using KB.Master.Core.Events;

namespace KB.Master.Devices.Monitoring;

/// <summary>
/// Монитор соединений KB MASTER.
///
/// Отслеживает время последнего успешного обмена
/// с каждым зарегистрированным устройством.
///
/// При обнаружении потери связи:
/// 1. Изменяет состояние соединения.
/// 2. Создаёт событие DeviceDisconnected.
/// 3. Передаёт событие в общую систему событий.
///
/// Важно:
/// Монитор не управляет оборудованием и не меняет
/// его рабочее состояние (Ready, Busy, Fault и т.д.).
/// </summary>
public sealed class DeviceConnectionMonitor
{
    // Реестр содержит все зарегистрированные устройства.
    private readonly IDeviceRegistry _registry;

    // Издатель передаёт события другим подсистемам.
    private readonly IDeviceEventPublisher _eventPublisher;

    /// <summary>
    /// Создаёт монитор соединений.
    ///
    /// Зависимости передаются через конструктор.
    /// Это позволяет серверу автоматически создавать
    /// и связывать необходимые компоненты.
    /// </summary>
    public DeviceConnectionMonitor(
        IDeviceRegistry registry,
        IDeviceEventPublisher eventPublisher)
    {
        _registry = registry
            ?? throw new ArgumentNullException(nameof(registry));

        _eventPublisher = eventPublisher
            ?? throw new ArgumentNullException(nameof(eventPublisher));
    }

    /// <summary>
    /// Проверяет все зарегистрированные устройства.
    ///
    /// currentTime — текущее время проверки.
    /// timeout — максимально допустимое время без ответа.
    ///
    /// Возвращает количество устройств,
    /// у которых была обнаружена потеря связи.
    /// </summary>
    public int CheckTimeouts(
     DateTimeOffset currentTime,
     TimeSpan timeout)
    {
        int disconnectedCount = 0;

        foreach (Device device in _registry.GetAll())
        {
            // Проверяем только устройства, которые сейчас подключены.
            if (device.ConnectionState != DeviceConnectionState.Connected)
                continue;

            DateTimeOffset? lastSeen = device.LastSeen;

            if (lastSeen is null)
                continue;

            // Проверяем, истёк ли интервал ожидания ответа.
            if (currentTime - lastSeen.Value <= timeout)
                continue;

            // Атомарно фиксируем потерю связи.
            DeviceConnectionTransition transition =
                device.MarkConnectionLost();

            // Если другой поток уже зафиксировал потерю,
            // повторно событие не публикуем.
            if (transition != DeviceConnectionTransition.Disconnected)
                continue;

            _eventPublisher.Publish(
                new DeviceEvent(
                    device.Id,
                    DeviceEventType.DeviceDisconnected,
                    "Connection lost."));

            disconnectedCount++;
        }

        return disconnectedCount;
    }
}