using System.Threading.Channels;
using KB.Master.Core.Events;
using KB.Master.Core.Incidents;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace KB.Master.Server.Storage;

/// <summary>
/// Фоновая служба сохранения системных событий.
///
/// Получает события через ISystemEventPublisher,
/// помещает их в очередь и последовательно
/// записывает в постоянное JSONL-хранилище.
/// </summary>
public sealed class SystemIncidentPersistenceService : IHostedService
{
    private readonly ISystemEventPublisher _eventPublisher;
    private readonly ISystemIncidentStore _incidentStore;
    private readonly ILogger<SystemIncidentPersistenceService> _logger;

    // Очередь обеспечивает последовательную обработку событий.
    private readonly Channel<SystemEvent> _channel =
        Channel.CreateUnbounded<SystemEvent>(
            new UnboundedChannelOptions
            {
                SingleReader = true,
                SingleWriter = false
            });

    private Task? _processingTask;

    public SystemIncidentPersistenceService(
        ISystemEventPublisher eventPublisher,
        ISystemIncidentStore incidentStore,
        ILogger<SystemIncidentPersistenceService> logger)
    {
        _eventPublisher = eventPublisher;
        _incidentStore = incidentStore;
        _logger = logger;
    }

    /// <summary>
    /// Запускает обработчик очереди и подписывается
    /// на публикацию системных событий.
    /// </summary>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _processingTask = ProcessQueueAsync();

        _eventPublisher.EventPublished += OnEventPublished;

        _logger.LogInformation(
            "System incident persistence service started.");

        return Task.CompletedTask;
    }

    /// <summary>
    /// Принимает событие и помещает его в очередь.
    /// Самостоятельную запись в файл здесь не выполняем.
    /// </summary>
    private void OnEventPublished(SystemEvent systemEvent)
    {
        if (!_channel.Writer.TryWrite(systemEvent))
        {
            _logger.LogError(
                "Failed to enqueue system event {EventId}.",
                systemEvent.EventId);
        }
    }

    /// <summary>
    /// Последовательно обрабатывает очередь событий.
    /// </summary>
    private async Task ProcessQueueAsync()
    {
        await foreach (SystemEvent systemEvent in
            _channel.Reader.ReadAllAsync())
        {
            try
            {
                await _incidentStore.AppendAsync(systemEvent);

                _logger.LogInformation(
                    "System event {EventId} persisted. Type: {EventType}.",
                    systemEvent.EventId,
                    systemEvent.Type);
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Failed to persist system event {EventId}.",
                    systemEvent.EventId);
            }
        }
    }

    /// <summary>
    /// Отписывается от событий, закрывает очередь
    /// и ожидает завершения обработки оставшихся событий.
    /// </summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _eventPublisher.EventPublished -= OnEventPublished;

        _channel.Writer.TryComplete();

        if (_processingTask is not null)
        {
            await _processingTask.WaitAsync(cancellationToken);
        }

        _logger.LogInformation(
            "System incident persistence service stopped.");
    }
}