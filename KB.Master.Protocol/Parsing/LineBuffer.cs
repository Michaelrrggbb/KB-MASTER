using System.Text;

namespace KB.Master.Protocol.Parsing;

/// <summary>
/// Собирает отдельные строки из фрагментов входящего потока.
///
/// Последовательный порт не гарантирует, что одно событие
/// DataReceived будет содержать целую строку.
///
/// Например, контроллер может передать:
/// Фрагмент 1: "STATE:Re"
/// Фрагмент 2: "ady X:10"
/// Фрагмент 3: "\n"
///
/// LineBuffer объединит их в одну строку:
/// "STATE:Ready X:10"
///
/// Также поддерживает несколько строк в одном фрагменте.
/// </summary>
public sealed class LineBuffer
{
    private readonly StringBuilder _buffer = new();

    private readonly int _maximumLineLength;

    // Если строка превысила допустимую длину,
    // игнорируем остаток до следующего перевода строки.
    private bool _discardingLine;

    /// <summary>
    /// Количество отброшенных слишком длинных строк.
    /// </summary>
    public int DiscardedLineCount { get; private set; }

    public LineBuffer(int maximumLineLength = 4096)
    {
        if (maximumLineLength <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumLineLength),
                "Максимальная длина строки должна быть больше нуля.");
        }

        _maximumLineLength = maximumLineLength;
    }

    /// <summary>
    /// Добавляет очередной фрагмент входящих данных.
    ///
    /// Возвращает все полные строки, полученные после добавления.
    /// Неполная строка остаётся во внутреннем буфере.
    /// </summary>
    public IReadOnlyList<string> Append(string fragment)
    {
        ArgumentNullException.ThrowIfNull(fragment);

        var completedLines = new List<string>();

        foreach (char character in fragment)
        {
            // Перевод строки завершает текущую запись.
            if (character == '\n')
            {
                if (_discardingLine)
                {
                    _discardingLine = false;
                    _buffer.Clear();
                    continue;
                }

                string line = _buffer.ToString();

                _buffer.Clear();

                // Убираем CR из последовательности CRLF.
                line = line.TrimEnd('\r');

                // Пустые строки не передаём парсеру.
                if (!string.IsNullOrWhiteSpace(line))
                {
                    completedLines.Add(line);
                }

                continue;
            }

            // Продолжаем отбрасывать слишком длинную строку.
            if (_discardingLine)
            {
                continue;
            }

            // Защита от некорректных или чрезмерно длинных данных.
            if (_buffer.Length >= _maximumLineLength)
            {
                _buffer.Clear();
                _discardingLine = true;
                DiscardedLineCount++;
                continue;
            }

            _buffer.Append(character);
        }

        return completedLines;
    }

    /// <summary>
    /// Сбрасывает незавершённую строку и состояние буфера.
    /// </summary>
    public void Reset()
    {
        _buffer.Clear();
        _discardingLine = false;
    }
}
