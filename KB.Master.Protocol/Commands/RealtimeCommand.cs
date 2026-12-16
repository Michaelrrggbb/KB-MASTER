namespace KB.Master.Protocol.Commands;

/// <summary>
/// Команды реального времени KB CNC.
/// Передаются без перевода строки и не должны ожидать
/// завершения очереди обычных G-code-команд.
/// </summary>
public enum RealtimeCommand
{
    /// <summary>
    /// Программная остановка текущего движения.
    /// Не является аппаратным аварийным остановом.
    /// </summary>
    Pause,

    /// <summary>
    /// Продолжение выполнения после программной паузы.
    /// </summary>
    Resume,

    /// <summary>
    /// Запрос текущего состояния контроллера.
    /// </summary>
    QueryStatus
}
