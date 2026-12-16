namespace KB.Master.Protocol.Commands;

/// <summary>
/// Форматирует команды перед отправкой контроллеру KB CNC.
///
/// Обычные G-code команды передаются с переводом строки
/// на транспортном уровне.
///
/// Команды реального времени передаются отдельными символами.
/// </summary>
public sealed class ControllerCommandFormatter
{
    /// <summary>
    /// Максимальная допустимая длина одной команды G-code.
    /// </summary>
    public const int MaximumCommandLength = 256;

    /// <summary>
    /// Проверяет и нормализует обычную G-code команду.
    /// </summary>
    public string FormatGCode(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            throw new ArgumentException(
                "Команда G-code не может быть пустой.",
                nameof(command));
        }

        string normalized = command.Trim();

        if (normalized.Length > MaximumCommandLength)
        {
            throw new ArgumentException(
                $"Длина команды превышает {MaximumCommandLength} символов.",
                nameof(command));
        }

        foreach (char character in normalized)
        {
            if (character < 0x20 || character > 0x7E)
            {
                throw new ArgumentException(
                    "Команда содержит недопустимые символы.",
                    nameof(command));
            }
        }

        return normalized;
    }

    /// <summary>
    /// Преобразует команду реального времени в управляющий символ.
    ///
    /// ! — программная остановка;
    /// ~ — продолжение;
    /// ? — запрос состояния.
    /// </summary>
    public char FormatRealtime(RealtimeCommand command)
    {
        return command switch
        {
            RealtimeCommand.Pause => '!',
            RealtimeCommand.Resume => '~',
            RealtimeCommand.QueryStatus => '?',

            _ => throw new ArgumentOutOfRangeException(
                nameof(command),
                command,
                "Неизвестная команда реального времени.")
        };
    }
}