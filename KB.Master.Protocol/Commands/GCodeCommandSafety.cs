using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace KB.Master.Protocol.Commands;

/// <summary>
/// Консервативно определяет G-code команды, которые могут вызвать движение.
/// Используется интерфейсом для дополнительного подтверждения оператора.
/// Это не заменяет аппаратную защиту, концевики или аварийную остановку.
/// При неизвестной G-команде классификатор выбирает безопасный вариант:
/// считает команду потенциально опасной и требует подтверждения.
/// </summary>
public static class GCodeCommandSafety
{
    // Команды движения и циклы, способные перемещать оси.
    private static readonly HashSet<decimal> MotionCodes =
    [
        0m, 1m, 2m, 3m, 10m, 28m, 30m, 38m, 53m,
        81m, 82m, 83m, 84m, 85m, 86m, 87m, 88m, 89m
    ];

    // Известные команды G, которые сами по себе не запускают движение.
    // Это не полный список диалектов CNC: неизвестные команды обрабатываются
    // консервативно и требуют подтверждения оператора.
    private static readonly HashSet<decimal> KnownNonMotionCodes =
    [
        4m, 17m, 18m, 19m, 20m, 21m,
        40m, 41m, 42m, 43m, 49m,
        54m, 55m, 56m, 57m, 58m, 59m,
        80m, 90m, 91m
    ];

    private static readonly Regex WordPattern = new(
        @"(?<letter>[A-Za-z])(?<number>[+-]?(?:\d+(?:\.\d*)?|\.\d+))",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly HashSet<char> AxisLetters =
    [
        'X', 'Y', 'Z', 'A', 'B', 'C', 'U', 'V', 'W'
    ];

    /// <summary>
    /// Возвращает true, если строка может вызвать перемещение станка
    /// либо содержит неизвестную G-команду, которую нельзя безопасно
    /// классифицировать без знания диалекта контроллера.
    /// </summary>
    public static bool MayMoveMachine(string? command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return false;

        string code = RemoveComments(command).Trim();

        if (code.Length == 0 || code.StartsWith('%'))
            return false;

        MatchCollection words = WordPattern.Matches(code);
        if (words.Count == 0)
            return false;

        // N-номер кадра не влияет на классификацию.
        int firstWord = 0;
        if (words[0].Groups["letter"].Value.Equals("N", StringComparison.OrdinalIgnoreCase))
            firstWord = 1;

        for (int i = firstWord; i < words.Count; i++)
        {
            Match word = words[i];
            char letter = char.ToUpperInvariant(word.Groups["letter"].Value[0]);

            if (AxisLetters.Contains(letter))
                return true;

            if (letter != 'G')
                continue;

            if (!decimal.TryParse(
                    word.Groups["number"].Value,
                    NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,
                    out decimal gCode))
            {
                return true;
            }

            if (MotionCodes.Contains(gCode))
                return true;

            // G38.x — probing cycle. Любой вариант считается потенциальным движением.
            if (gCode >= 38m && gCode < 39m)
                return true;

            if (!KnownNonMotionCodes.Contains(gCode))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Удаляет комментарии в круглых скобках (включая вложенные)
    /// и комментарий от ';' до конца строки.
    /// </summary>
    private static string RemoveComments(string command)
    {
        int semicolonIndex = command.IndexOf(';');
        if (semicolonIndex >= 0)
            command = command[..semicolonIndex];

        var result = new System.Text.StringBuilder(command.Length);
        int commentDepth = 0;

        foreach (char character in command)
        {
            if (character == '(')
            {
                commentDepth++;
                continue;
            }

            if (character == ')' && commentDepth > 0)
            {
                commentDepth--;
                continue;
            }

            if (commentDepth == 0)
                result.Append(character);
        }

        // Незакрытый комментарий отбрасывает остаток строки.
        return result.ToString();
    }
}
