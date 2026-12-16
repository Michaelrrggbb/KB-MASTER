using KB.Master.Core.Devices;
using KB.Master.Core.Events;
using KB.Master.Core.Identity;
namespace KB.Master.Server;
/// <summary>
/// Программная имитация контроллера CNC-001.
///
/// Генерирует условные ответы heartbeat,
/// имитирует отключение и восстановление связи.
///
/// Все события передаются через общую систему
/// событий KB MASTER.
///
/// Это тестовый компонент, а не настоящий драйвер CNC.
/// </summary>
public sealed class VirtualCncWorker(
ILogger<VirtualCncWorker> logger,
IDeviceRegistry registry,
IDeviceEventPublisher eventPublisher) : BackgroundService
{
    // Интервал между условными ответами контроллера.
    private static readonly TimeSpan HeartbeatInterval =
    TimeSpan.FromSeconds(1);
    // Через 10 секунд прекращаем отправлять heartbeat.
    private const int DisconnectAtTick = 10;
    // Через 18 секунд начинаем отвечать снова.
    private const int ReconnectAtTick = 18;
    protected override async Task ExecuteAsync(
    CancellationToken stoppingToken)
    {
        // Создаём модель виртуального оборудования.
        var device = new Device(
        new DeviceId("CNC-001"),
        "Virtual CNC Machine");
        // Устанавливаем начальное рабочее состояние.
        device.UpdateState(DeviceState.Ready);
        // Регистрируем оборудование в общем реестре.
        if (!registry.Register(device))
        {
            logger.LogWarning(
            "Virtual CNC-001 is already registered.");
            return;
        }
        // Публикуем событие регистрации.
        eventPublisher.Publish(
        new DeviceEvent(
        device.Id,
        DeviceEventType.DeviceRegistered,
        "Virtual CNC-001 registered."));
        logger.LogInformation(
        "Virtual CNC-001 registered.");
        // --------------------------------------------------
        // ПЕРВОЕ ПОДКЛЮЧЕНИЕ
        // --------------------------------------------------
        // MarkSeen возвращает результат перехода состояния.
        DeviceConnectionTransition initialTransition =
        device.MarkSeen();
        // Публикуем событие только при реальном переходе.
        PublishConnectionTransition(
        device,
        initialTransition);
        logger.LogInformation(
        "CNC-001 connected. State: {State}",
        device.State);
        // Создаём таймер heartbeat.
        using var timer = new PeriodicTimer(HeartbeatInterval);
        int tick = 0;
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                tick++;
                // --------------------------------------------------
                // ИМИТАЦИЯ ПОТЕРИ СВЯЗИ
                // --------------------------------------------------
                if (tick == DisconnectAtTick)
                {
                    logger.LogWarning(
                    "SIMULATION: CNC-001 stopped sending heartbeat.");
                    // Не обновляем LastSeen.
                    // Монитор самостоятельно обнаружит таймаут.
                    continue;
                }
                // Пока связь условно отсутствует,
                // виртуальный контроллер не отвечает.
                if (tick > DisconnectAtTick &&
                tick < ReconnectAtTick)
                {
                    continue;
                }
                // --------------------------------------------------
                // ИМИТАЦИЯ ВОССТАНОВЛЕНИЯ СВЯЗИ
                // --------------------------------------------------
                if (tick == ReconnectAtTick)
                {
                    // Получаем результат перехода.
                    // Если монитор успел обнаружить потерю связи,
                    // результатом будет Reconnected.
                    DeviceConnectionTransition transition =
                    device.MarkSeen();
                    // Публикуем только фактически произошедший переход.
                    PublishConnectionTransition(
                    device,
                    transition);
                    logger.LogInformation(
                    "SIMULATION: CNC-001 heartbeat restored.");
                    continue;
                }
                // --------------------------------------------------
                // ОБЫЧНЫЙ HEARTBEAT
                // --------------------------------------------------
                // Имитируем получение очередного ответа.
                // При отсутствии изменения состояния
                // MarkSeen вернёт None.
                device.MarkSeen();
            }
        }
        catch (OperationCanceledException)
        when (stoppingToken.IsCancellationRequested)
        {
            // Штатное завершение фоновой службы.
        }
        logger.LogInformation(
        "Virtual CNC-001 stopped.");
    }
    /// <summary>
    /// Преобразует результат перехода связи
    /// в соответствующее системное событие.
    /// </summary>
    private void PublishConnectionTransition(
    Device device,
    DeviceConnectionTransition transition)
    {
        switch (transition)
        {
            case DeviceConnectionTransition.Connected:
                eventPublisher.Publish(
                new DeviceEvent(
                device.Id,
                DeviceEventType.DeviceConnected,
                "Connection established."));
                logger.LogInformation(
                "{DeviceId}: connection established.",
                device.Id);
                break;
            case DeviceConnectionTransition.Reconnected:
                eventPublisher.Publish(
                new DeviceEvent(
                device.Id,
                DeviceEventType.DeviceReconnected,
                "Connection restored."));
                logger.LogInformation(
                "{DeviceId}: connection restored.",
                device.Id);
                break;
            case DeviceConnectionTransition.Disconnected:
                eventPublisher.Publish(
                new DeviceEvent(
                device.Id,
                DeviceEventType.DeviceDisconnected,
                "Connection lost."));
                logger.LogWarning(
                "{DeviceId}: connection lost.",
                device.Id);
                break;
            case DeviceConnectionTransition.None:
                // Ничего не изменилось — событие не требуется.
                break;
        }
    }
}