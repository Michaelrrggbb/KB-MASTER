namespace KB.Master.Communication;

/// <summary>
/// Общий интерфейс транспортного уровня KB MASTER.
///
/// Транспорт отвечает только за передачу данных.
/// Он не разбирает G-code и не интерпретирует сообщения контроллера.
/// </summary>
public interface ITransport
{
    /// <summary>
    /// Показывает, установлено ли соединение.
    /// </summary>
    bool IsConnected { get; }

    /// <summary>
    /// Вызывается при получении очередного фрагмента данных.
    ///
    /// Фрагмент не обязательно содержит целую строку:
    /// транспорт может получить половину сообщения
    /// или сразу несколько сообщений.
    /// </summary>
    event Action<string>? DataReceived;

    /// <summary>
    /// Сообщает об ошибке самого транспортного соединения.
    /// </summary>
    event Action<Exception>? CommunicationError;

    /// <summary>
    /// Вызывается, если пользовательский обработчик события
    /// DataReceived завершился исключением.
    ///
    /// Это не обязательно означает неисправность COM-порта.
    /// </summary>
    event Action<Exception>? CallbackError;

    /// <summary>
    /// Передаёт одну текстовую строку.
    /// Транспорт добавляет окончание строки самостоятельно.
    /// </summary>
    void SendLine(string line);

    /// <summary>
    /// Передаёт отдельный символ без окончания строки.
    ///
    /// Примеры: !, ~, ?
    /// </summary>
    void SendRealtime(char symbol);

    /// <summary>
    /// Закрывает соединение и освобождает ресурсы.
    /// </summary>
    void Close();
}