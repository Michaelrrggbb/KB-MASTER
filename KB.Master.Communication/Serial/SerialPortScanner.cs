using System.Globalization;
using System.IO.Ports;

namespace KB.Master.Communication.Serial;

/// <summary>
/// Поиск доступных последовательных портов.
/// </summary>
public static class SerialPortScanner
{
    /// <summary>
    /// Возвращает список доступных портов.
    ///
    /// COM-порты сортируются по числовому номеру:
    /// COM1, COM2, COM3, COM10.
    /// </summary>
    public static IReadOnlyList<string> GetAvailablePorts()
    {
        return SortPortNames(SerialPort.GetPortNames());
    }

    /// <summary>
    /// Сортирует названия портов.
    ///
    /// Отдельный метод позволяет проверять сортировку
    /// без подключения реального оборудования.
    /// </summary>
    public static IReadOnlyList<string> SortPortNames(
        IEnumerable<string> portNames)
    {
        ArgumentNullException.ThrowIfNull(portNames);

        return portNames
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => IsComPort(name) ? 0 : 1)
            .ThenBy(name =>
                TryGetComPortNumber(name, out int number)
                    ? number
                    : int.MaxValue)
            .ThenBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>
    /// Проверяет, является ли имя именем COM-порта.
    /// </summary>
    private static bool IsComPort(string name)
    {
        return TryGetComPortNumber(name, out _);
    }

    /// <summary>
    /// Извлекает числовой номер COM-порта.
    ///
    /// Например:
    /// COM3  -> 3
    /// COM10 -> 10
    /// </summary>
    private static bool TryGetComPortNumber(
        string name,
        out int number)
    {
        number = 0;

        if (!name.StartsWith(
                "COM",
                StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (name.Length <= 3)
        {
            return false;
        }

        return int.TryParse(
            name.AsSpan(3),
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out number);
    }
}