using System.Text.Json.Serialization;

namespace KB.Master.Core.Events;

/// <summary>
/// Системное событие KB MASTER.
///
/// В отличие от DeviceEvent, не привязано
/// к конкретному станку или контроллеру.
/// </summary>
public sealed record SystemEvent
{
    public Guid EventId { get; }
    public string Source { get; }
    public SystemEventType Type { get; }
    public DateTimeOffset OccurredAt { get; }
    public string Message { get; }

    /// <summary>
    /// Создание нового системного события.
    /// Идентификатор и время генерируются автоматически.
    /// </summary>
    public SystemEvent(
        string source,
        SystemEventType type,
        string message)
        : this(
            Guid.NewGuid(),
            source,
            type,
            DateTimeOffset.UtcNow,
            message)
    {
    }

    /// <summary>
    /// Восстановление события из постоянного хранилища.
    /// Сохраняет первоначальный ID и время возникновения.
    /// Используется JSON-десериализатором.
    /// </summary>
    [JsonConstructor]
    public SystemEvent(
        Guid eventId,
        string source,
        SystemEventType type,
        DateTimeOffset occurredAt,
        string message)
    {
        if (eventId == Guid.Empty)
            throw new ArgumentException("Event ID cannot be empty.");

        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("Source cannot be empty.");

        if (!Enum.IsDefined(type))
            throw new ArgumentOutOfRangeException(nameof(type));

        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("Message cannot be empty.");

        EventId = eventId;
        Source = source.Trim();
        Type = type;
        OccurredAt = occurredAt;
        Message = message;
    }
}