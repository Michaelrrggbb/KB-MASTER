using System.Collections.ObjectModel;
using System.Globalization;

namespace KB.Master.Protocol.Messages;

/// <summary>
/// Набор параметров состояния контроллера KB CNC.
///
/// Значения сохраняются в текстовом виде, поскольку
/// состав параметров может расширяться вместе с прошивкой.
/// Для числовых значений предусмотрены методы преобразования.
/// </summary>
public sealed class ControllerStatus
{
    private readonly IReadOnlyDictionary<string, string> _values;

    public IReadOnlyDictionary<string, string> Values => _values;

    public ControllerStatus(
        IEnumerable<KeyValuePair<string, string>> values)
    {
        ArgumentNullException.ThrowIfNull(values);

        var dictionary = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var pair in values)
        {
            if (string.IsNullOrWhiteSpace(pair.Key))
                throw new ArgumentException(
                    "Имя параметра не может быть пустым.",
                    nameof(values));

            if (pair.Value is null)
                throw new ArgumentException(
                    "Значение параметра не может быть null.",
                    nameof(values));

            dictionary[pair.Key.Trim()] = pair.Value.Trim();
        }

        if (dictionary.Count == 0)
            throw new ArgumentException(
                "Состояние должно содержать хотя бы один параметр.",
                nameof(values));

        _values = new ReadOnlyDictionary<string, string>(dictionary);
    }

    /// <summary>
    /// Возвращает текстовое значение параметра.
    /// </summary>
    public bool TryGetValue(string key, out string value)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            value = string.Empty;
            return false;
        }

        return _values.TryGetValue(key, out value!);
    }

    /// <summary>
    /// Получает числовое значение с инвариантным форматом.
    /// Поддерживаются десятичные точки и экспоненциальная запись.
    /// </summary>
    public bool TryGetDouble(string key, out double value)
    {
        value = default;

        return TryGetValue(key, out string text)
            && double.TryParse(
                text,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out value)
            && double.IsFinite(value);
    }

    public bool TryGetInt32(string key, out int value)
    {
        value = default;

        return TryGetValue(key, out string text)
            && int.TryParse(
                text,
                NumberStyles.Integer,
                CultureInfo.InvariantCulture,
                out value);
    }

    public string? State =>
        TryGetValue("STATE", out string value) ? value : null;

    public string? Drivers =>
        TryGetValue("DRIVERS", out string value) ? value : null;

    public string? Mode =>
        TryGetValue("MODE", out string value) ? value : null;

    public string? Units =>
        TryGetValue("UNITS", out string value) ? value : null;

    public double? X => GetCoordinate("X");

    public double? Y => GetCoordinate("Y");

    public double? Z => GetCoordinate("Z");

    public double? A => GetCoordinate("A");

    public double? B => GetCoordinate("B");

    public double? C => GetCoordinate("C");

    public double? Feed => GetCoordinate("FEED");

    private double? GetCoordinate(string key)
    {
        if (TryGetDouble(key, out double value)) return value;
        // Fallback for callers constructing a status directly from a Grbl frame.
        string positionKey = TryGetValue("MPos", out _) ? "MPos" : "WPos";
        if (TryGetValue(positionKey, out string vector))
        {
            string[] coordinates = vector.Split(',');
            int index = key switch { "X" => 0, "Y" => 1, "Z" => 2, _ => -1 };
            if (index >= 0 && coordinates.Length > index &&
                double.TryParse(coordinates[index], NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                double.IsFinite(value)) return value;
        }
        return null;
    }
}