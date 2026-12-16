namespace KB.Master.Protocol.Messages;

/// <summary>
/// Категория сообщения, полученного от контроллера.
/// </summary>
public enum ControllerMessageKind
{
    /// <summary>
    /// Контроллер подтвердил обработку команды.
    /// </summary>
    Acknowledgement,

    /// <summary>
    /// Контроллер сообщил об ошибке.
    /// </summary>
    Error,

    /// <summary>
    /// Получен набор параметров состояния контроллера.
    /// </summary>
    Status,

    /// <summary>
    /// Информационное сообщение.
    /// </summary>
    Information,

    /// <summary>
    /// Сообщение не удалось классифицировать.
    /// </summary>
    Unknown
}
