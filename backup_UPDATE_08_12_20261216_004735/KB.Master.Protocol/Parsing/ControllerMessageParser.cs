using System.Text.RegularExpressions;
using KB.Master.Protocol.Messages;

namespace KB.Master.Protocol.Parsing;

/// <summary>
/// Разбирает текстовые сообщения, поступающие от контроллера KB CNC.
///
/// На вход поступает одна завершённая строка.
/// Разделение входящего потока на строки выполняет LineBuffer.
///
/// Поддерживаемые типы:
/// - ok                  подтверждение;
/// - error               ошибка;
/// - alarm               аварийное сообщение;
/// - STATE=Ready X=10    состояние контроллера;
/// - остальные строки   информационные или неизвестные.
/// </summary>
public sealed class ControllerMessageParser
{
    // Находит пары вида STATE=Ready, X=10.5, FEED=100.
    private static readonly Regex ParameterRegex = new(
        @"(?<key>[A-Za-z][A-Za-z0-9_]*)\s*[:=]\s*(?<value>[^\s,;]+)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    // Параметры, характерные для сообщения состояния KB CNC.
    private static readonly HashSet<string> StatusKeys =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "STATE",
            "DRIVERS",
            "MODE",
            "UNITS",
            "X",
            "Y",
            "Z",
            "A",
            "B",
            "C",
            "FEED"
        };

    /// <summary>
    /// Разбирает одну строку от контроллера.
    /// </summary>
    public ControllerMessage Parse(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            throw new ArgumentException(
                "Строка сообщения не может быть пустой.",
                nameof(line));
        }

        string rawText = line.Trim();

        // Подтверждение выполнения команды.
        if (StartsWithToken(rawText, "ok"))
        {
            return new ControllerMessage(
                ControllerMessageKind.Acknowledgement,
                rawText,
                rawText.Length > 2
                    ? rawText[2..].Trim()
                    : null);
        }

        // Ошибки контроллера.
        if (StartsWithToken(rawText, "error") ||
            StartsWithToken(rawText, "alarm"))
        {
            return new ControllerMessage(
                ControllerMessageKind.Error,
                rawText,
                rawText);
        }

        // Проверяем, содержит ли строка параметры состояния.
        Dictionary<string, string> parameters = ParseParameters(rawText);

        bool containsStatusParameter = parameters.Keys.Any(
            key => StatusKeys.Contains(key));

        if (containsStatusParameter)
        {
            return new ControllerMessage(
                ControllerMessageKind.Status,
                rawText,
                status: new ControllerStatus(parameters));
        }

        // Информационные сообщения.
        if (StartsWithToken(rawText, "info") ||
            StartsWithToken(rawText, "warning"))
        {
            return new ControllerMessage(
                ControllerMessageKind.Information,
                rawText,
                rawText);
        }

        // Неизвестный формат не теряем.
        // Сохраняем исходную строку для диагностики.
        return new ControllerMessage(
            ControllerMessageKind.Unknown,
            rawText,
            rawText);
    }

    /// <summary>
    /// Безопасная попытка разбора строки.
    /// Возвращает false только для пустого ввода.
    /// </summary>
    public bool TryParse(
        string? line,
        out ControllerMessage? message)
    {
        message = null;

        if (string.IsNullOrWhiteSpace(line))
            return false;

        message = Parse(line);
        return true;
    }

    /// <summary>
    /// Извлекает параметры из строки.
    /// </summary>
    private static Dictionary<string, string> ParseParameters(
        string line)
    {
        var parameters = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase);

        foreach (Match match in ParameterRegex.Matches(line))
        {
            string key = match.Groups["key"].Value;
            string value = match.Groups["value"].Value;
            parameters[key] = value;
        }

        return parameters;
    }

    /// <summary>
    /// Проверяет, начинается ли строка с отдельного токена.
    ///
    /// Например:
    /// error: мотор не отвечает — true;
    /// error42 — false.
    /// </summary>
    private static bool StartsWithToken(
        string line,
        string token)
    {
        if (!line.StartsWith(
                token,
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (line.Length == token.Length)
            return true;

        char next = line[token.Length];

        return char.IsWhiteSpace(next) ||
               next == ':' ||
               next == '=';
    }
};