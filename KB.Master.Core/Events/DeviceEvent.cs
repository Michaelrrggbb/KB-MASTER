using KB.Master.Core.Identity;

namespace KB.Master.Core.Events;

/// <summary>
/// Модель события оборудования KB MASTER.
///
/// Содержит информацию о том:
/// - какое оборудование вызвало событие;
/// - что именно произошло;
/// - когда это произошло;
/// - какое сообщение нужно передать получателям.
///
/// Объект неизменяемый после создания.
/// Это важно, чтобы разные подсистемы не могли
/// случайно изменить уже опубликованное событие.
/// </summary>
public sealed record DeviceEvent
{
    /// <summary>
    /// Уникальный идентификатор события.
    ///
    /// Позволит в будущем:
    /// - находить конкретное событие в базе;
    /// - исключать дубли;
    /// - связывать события между собой.
    /// </summary>
    public Guid EventId { get; }

    /// <summary>
    /// Идентификатор оборудования,
    /// которое вызвало событие.
    ///
    /// Примеры: CNC-001, TPA-001, ROB-001.
    /// </summary>
    public DeviceId DeviceId { get; }

    /// <summary>
    /// Тип произошедшего события.
    /// </summary>
    public DeviceEventType Type { get; }

    /// <summary>
    /// Время возникновения события.
    ///
    /// Используем UTC, чтобы устройства из разных
    /// часовых поясов имели единое время событий.
    /// </summary>
    public DateTimeOffset OccurredAt { get; }

    /// <summary>
    /// Человекочитаемое описание события.
    /// Например: "Connection lost".
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// Создаёт новое событие оборудования.
    /// </summary>
    public DeviceEvent(
        DeviceId deviceId,
        DeviceEventType type,
        string message)
    {
        // Не допускаем создание события без ID оборудования.
        if (string.IsNullOrWhiteSpace(deviceId.Value))
        {
            throw new ArgumentException(
                "Device ID cannot be empty.",
                nameof(deviceId));
        }

        // Проверяем, что тип события действительно существует.
        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(
                nameof(type),
                "Unknown device event type.");
        }

        // У события обязательно должно быть описание.
        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException(
                "Event message cannot be empty.",
                nameof(message));
        }

        // Генерируем уникальный ID.
        EventId = Guid.NewGuid();

        // Запоминаем источник события.
        DeviceId = deviceId;

        // Запоминаем тип события.
        Type = type;

        // Фиксируем время создания события.
        OccurredAt = DateTimeOffset.UtcNow;

        // Сохраняем описание.
        Message = message;
    }
/// <summary>
    /// Закрытый конструктор для восстановления
    /// ранее сохранённого события.
    ///
    /// В отличие от обычного конструктора,
    /// здесь мы не генерируем новый EventId
    /// и не устанавливаем текущее время.
    ///
    /// Используем исходные данные из хранилища.
    /// </summary>
    private DeviceEvent(
        Guid eventId,
        DeviceId deviceId,
        DeviceEventType type,
        DateTimeOffset occurredAt,
        string message)
    {
        if (eventId == Guid.Empty)
        {
            throw new ArgumentException(
                "Event ID cannot be empty.",
                nameof(eventId));
        }

        if (string.IsNullOrWhiteSpace(deviceId.Value))
        {
            throw new ArgumentException(
                "Device ID cannot be empty.",
                nameof(deviceId));
        }

        if (!Enum.IsDefined(type))
        {
            throw new ArgumentOutOfRangeException(
                nameof(type));
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException(
                "Event message cannot be empty.",
                nameof(message));
        }

        EventId = eventId;
        DeviceId = deviceId;
        Type = type;
        OccurredAt = occurredAt.ToUniversalTime();
        Message = message;
    }

    /// <summary>
    /// Восстанавливает событие из постоянного хранилища.
    ///
    /// Используется при чтении истории событий.
    /// </summary>
    public static DeviceEvent Restore(
        Guid eventId,
        DeviceId deviceId,
        DeviceEventType type,
        DateTimeOffset occurredAt,
        string message)
    {
        return new DeviceEvent(
            eventId,
            deviceId,
            type,
            occurredAt,
            message);
    }
}