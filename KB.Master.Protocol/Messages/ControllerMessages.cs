namespace KB.Master.Protocol.Messages;

/// <summary>
/// Нормализованное сообщение, полученное от контроллера.
/// Сохраняет исходную строку для диагностики.
/// </summary>
public sealed record ControllerMessage
{
    public ControllerMessageKind Kind { get; }

    /// <summary>
    /// Исходная строка без завершающих пробелов.
    /// </summary>
    public string RawText { get; }

    /// <summary>
    /// Текст сообщения, если он присутствует.
    /// </summary>
    public string? Text { get; }

    /// <summary>
    /// Распознанное состояние контроллера.
    /// Заполняется только для сообщений типа Status.
    /// </summary>
    public ControllerStatus? Status { get; }

    public ControllerMessage(
        ControllerMessageKind kind,
        string rawText,
        string? text = null,
        ControllerStatus? status = null)
    {
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));

        if (string.IsNullOrWhiteSpace(rawText))
            throw new ArgumentException(
                "Исходный текст сообщения не может быть пустым.",
                nameof(rawText));

        if (kind == ControllerMessageKind.Status && status is null)
            throw new ArgumentException(
                "Для сообщения Status необходимо состояние контроллера.",
                nameof(status));

        if (kind != ControllerMessageKind.Status && status is not null)
            throw new ArgumentException(
                "Состояние можно передавать только для сообщения Status.",
                nameof(status));

        Kind = kind;
        RawText = rawText.Trim();
        Text = text;
        Status = status;
    }
}