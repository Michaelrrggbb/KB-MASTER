using System.Threading.Channels;
using KB.Master.Core.Events;
using KB.Master.Core.Incidents;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KB.Master.Server.Storage;

/// <summary>
/// Фоновая служба сохранения событий оборудования.
///
/// Получает события от DeviceEventPublisher,
/// помещает их в очередь и последовательно записывает
/// в постоянное хранилище.
///
/// Запись на диск не выполняется непосредственно
/// внутри обработчика события.
/// </summary>
public sealed class IncidentPersistenceService : IHostedService
{
    private readonly IDeviceEventPublisher _eventPublisher;
    private readonly IIncidentStore _incidentStore;
    private readonly ILogger<IncidentPersistenceService> _logger;

    // Очередь событий между издателем и файловым хранилищем.
    // Unbounded выбран для первой версии, чтобы не отбрасывать
    // события из-за временной задержки записи на диск.
    private readonly Channel<DeviceEvent> _channel =
        Channel.CreateUnbounded<DeviceEvent>();

    private Task? _processingTask;

    public IncidentPersistenceService(
        IDeviceEventPublisher eventPublisher,
        IIncidentStore incidentStore,
        ILogger<IncidentPersistenceService> logger)
    {
        _eventPublisher = eventPublisher;
        _incidentStore = incidentStore;
        _logger = logger;
    }

    /// <summary>
    /// Запускает обработчик очереди и подписывается
    /// на публикацию событий оборудования.
    /// </summary>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        // Запускаем обработку очереди.
        _processingTask = ProcessQueueAsync();

        // Подписываемся на события после запуска обработчика.
        _eventPublisher.EventPublished += OnEventPublished;

        _logger.LogInformation(
            "Incident persistence service started.");

        return Task.CompletedTask;
    }

    /// <summary>
    /// Синхронный обработчик события.
    /// Только помещает событие в очередь.
    /// </summary>
    private void OnEventPublished(DeviceEvent deviceEvent)
    {
        if (!_channel.Writer.TryWrite(deviceEvent))
        {
            _logger.LogError(
                "Failed to enqueue incident event {EventId}.",
                deviceEvent.EventId);
        }
    }

    /// <summary>
    /// Последовательно извлекает события из очереди
    /// и сохраняет их в хранилище.
    /// </summary>
    private async Task ProcessQueueAsync()
    {
        await foreach (DeviceEvent deviceEvent
            in _channel.Reader.ReadAllAsync())
        {
            try
            {
                await _incidentStore.AppendAsync(deviceEvent);

                _logger.LogDebug(
                    "Incident saved: {EventId}, Device: {DeviceId}, Type: {Type}",
                    deviceEvent.EventId,
                    deviceEvent.DeviceId,
                    deviceEvent.Type);
            }
            catch (Exception exception)
            {
                // Ошибка записи не должна останавливать
                // обработку остальных событий.
                _logger.LogError(
                    exception,
                    "Failed to save incident {EventId}.",
                    deviceEvent.EventId);
            }
        }
    }

    /// <summary>
    /// Останавливает приём событий и дожидается
    /// сохранения всех событий, уже находящихся в очереди.
    /// </summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        // Сначала прекращаем получение новых событий.
        _eventPublisher.EventPublished -= OnEventPublished;

        // Сообщаем обработчику, что новых событий больше не будет.
        _channel.Writer.TryComplete();

        // Ждём, пока очередь полностью обработается.
        if (_processingTask is not null)
        {
            await _processingTask.WaitAsync(cancellationToken);
        }

        _logger.LogInformation(
            "Incident persistence service stopped.");
    }
}