using KB.Master.Core.Events;

namespace KB.Master.Core.Incidents;

/// <summary>
/// Контракт постоянного хранилища событий оборудования.
///
/// Core определяет, ЧТО умеет хранилище,
/// но не знает, КАК именно оно хранит данные.
///
/// Реализация может использовать:
/// - JSONL;
/// - SQLite;
/// - PostgreSQL;
/// - другую систему хранения.
///
/// Остальные компоненты KB MASTER работают
/// только через этот интерфейс.
/// </summary>
public interface IIncidentStore
{
    /// <summary>
    /// Сохраняет событие оборудования.
    ///
    /// Метод асинхронный, чтобы запись на диск
    /// не блокировала основной поток приложения.
    /// </summary>
    Task AppendAsync(
        DeviceEvent deviceEvent,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Возвращает сохранённые события.
    ///
    /// Пока загружаем всю историю.
    /// Позже добавим фильтрацию по устройству,
    /// типу события и временному диапазону.
    /// </summary>
    Task<IReadOnlyList<DeviceEvent>> ReadAllAsync(
        CancellationToken cancellationToken = default);
}