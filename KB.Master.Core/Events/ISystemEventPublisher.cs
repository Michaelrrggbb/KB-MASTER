namespace KB.Master.Core.Events;

/// <summary>
/// Интерфейс публикации системных событий KB MASTER.
///
/// Позволяет различным подсистемам приложения
/// сообщать о своих событиях без прямой зависимости
/// от механизма их хранения.
///
/// Например:
/// - загрузка конфигурации;
/// - ошибки файловой системы;
/// - запуск и остановка сервера;
/// - ошибки внутренних служб.
/// </summary>
public interface ISystemEventPublisher
{
    /// <summary>
    /// Событие возникает при публикации нового
    /// системного события.
    /// </summary>
    event Action<SystemEvent>? EventPublished;

    /// <summary>
    /// Публикует системное событие.
    /// </summary>
    void Publish(SystemEvent systemEvent);
}