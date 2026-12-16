using KB.Master.Core.Events;
using KB.Master.Devices.Monitoring;

namespace KB.Master.Server;

/// <summary>
/// Главная фоновая служба мониторинга KB MASTER.
///
/// Выполняет две задачи:
/// 1. Периодически проверяет соединения оборудования.
/// 2. Принимает события от общей системы событий
///    и записывает их в серверный журнал.
///
/// В будущем журнал можно будет дополнить
/// сохранением событий в SQLite.
/// </summary>
public class Worker(
    ILogger<Worker> logger,
    DeviceConnectionMonitor monitor,
    IDeviceEventPublisher eventPublisher) : BackgroundService
{
    // Интервал между проверками соединений.
    private static readonly TimeSpan CheckInterval =
        TimeSpan.FromSeconds(1);

    // Максимальное время ожидания ответа от устройства.
    private static readonly TimeSpan ConnectionTimeout =
        TimeSpan.FromSeconds(5);

    /// <summary>
    /// Основной цикл фоновой службы.
    /// </summary>
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        // Подписываемся на общий поток событий.
        //
        // Теперь все события, опубликованные другими
        // компонентами, будут поступать в этот обработчик.
        eventPublisher.EventPublished += OnDeviceEventPublished;

        logger.LogInformation(
            "KB MASTER Server started. Connection monitoring enabled.");

        // Создаём периодический таймер.
        using var timer = new PeriodicTimer(CheckInterval);

        try
        {
            // Основной цикл мониторинга.
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                // Проверяем все зарегистрированные устройства.
                int disconnected = monitor.CheckTimeouts(
                    DateTimeOffset.UtcNow,
                    ConnectionTimeout);

                // Выводим дополнительную статистику,
                // если за одну проверку обнаружены отключения.
                if (disconnected > 0)
                {
                    logger.LogWarning(
                        "Connection lost: {Count} device(s).",
                        disconnected);
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Отмена цикла означает штатную остановку сервера.
        }
        finally
        {
            // Обязательно снимаем подписку при остановке.
            // Это предотвращает вызов обработчика после завершения службы.
            eventPublisher.EventPublished -= OnDeviceEventPublished;
        }

        logger.LogInformation(
            "KB MASTER Server stopped.");
    }

    /// <summary>
    /// Обработчик поступивших событий оборудования.
    ///
    /// Вызывается автоматически издателем событий.
    /// </summary>
    private void OnDeviceEventPublished(DeviceEvent deviceEvent)
    {
        // Для каждого события выводим единый набор данных.
        logger.LogInformation(
            "DEVICE EVENT | Type: {EventType} | Device: {DeviceId} | Time: {OccurredAt} | Message: {Message}",
            deviceEvent.Type,
            deviceEvent.DeviceId,
            deviceEvent.OccurredAt,
            deviceEvent.Message);
    }
}