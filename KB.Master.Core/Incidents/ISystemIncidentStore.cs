using KB.Master.Core.Events;

namespace KB.Master.Core.Incidents;

/// <summary>
/// Контракт постоянного хранения системных событий KB MASTER.
///
/// Отдельный интерфейс позволяет независимо развивать
/// хранение системных событий и событий оборудования.
/// </summary>
public interface ISystemIncidentStore
{
    /// <summary>
    /// Сохраняет системное событие.
    /// </summary>
    Task AppendAsync(
        SystemEvent systemEvent,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Возвращает все сохранённые системные события.
    /// </summary>
    Task<IReadOnlyList<SystemEvent>> ReadAllAsync(
        CancellationToken cancellationToken = default);
}