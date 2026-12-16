using KB.Master.Core.Events;

namespace KB.Master.Devices;

/// <summary>
/// Реализация публикации системных событий KB MASTER.
///
/// Хранением событий этот класс не занимается.
/// Его задача — уведомлять подписчиков
/// о появлении нового системного события.
/// </summary>
public sealed class SystemEventPublisher : ISystemEventPublisher
{
    /// <summary>
    /// Событие для подписчиков.
    /// Вызывается при публикации нового системного события.
    /// </summary>
    public event Action<SystemEvent>? EventPublished;

    /// <summary>
    /// Передаёт системное событие всем подписчикам.
    /// </summary>
    public void Publish(SystemEvent systemEvent)
    {
        ArgumentNullException.ThrowIfNull(systemEvent);

        EventPublished?.Invoke(systemEvent);
    }
}