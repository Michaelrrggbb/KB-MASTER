namespace KB.Master.Protocol.Commands;

/// <summary>
/// Консервативно определяет G-code команды, которые могут вызвать движение.
/// Используется интерфейсом для дополнительного подтверждения оператора.
/// Это не заменяет аппаратную защиту, концевики или аварийную остановку.
/// </summary>
public static class GCodeCommandSafety
{
    private static readonly HashSet<int> MotionCodes =
    [
        0, 1, 2, 3, 28, 30, 38, 53,
        80, 81, 82, 83, 84, 85, 86, 87, 88, 89
    ];

    /// <summary>
    /// Возвращает true для распространённых команд линейного/дугового
    /// перемещения, возврата в начало, probing и циклов сверления.
    /// Неизвестные команды не блокируются этим классификатором.
    /// </summary>
    public static bool MayMoveMachine(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return false;

        string code = command.TrimStart();
        if (code.StartsWith('%')) return false;

        // Удаляем номер строки, если он присутствует: N120 G1 X10.
        if (code.Length > 0 && (code[0] == 'N' || code[0] == 'n'))
        {
            int index = 1;
            while (index < code.Length && char.IsDigit(code[index])) index++;
            code = code[index..].TrimStart();
        }

        if (code.Length < 2 || code[0] is not ('G' or 'g')) return false;

        int position = 1;
        while (position < code.Length && char.IsDigit(code[position])) position++;
        if (position == 1) return false;

        if (!int.TryParse(code.AsSpan(1, position - 1), out int number)) return false;

        // G38.x probing — дробная часть не меняет класс риска.
        if (number == 38) return true;
        return MotionCodes.Contains(number);
    }
}
