using System.Text.Json.Serialization;

namespace KB.Master.Core.Configuration;

/// <summary>
/// Конфигурация одной управляемой оси оборудования.
/// Поддерживает линейное и вращательное движение.
/// </summary>
public sealed class AxisConfiguration
{
    /// <summary>
    /// Обозначение оси: X, Y, Z, A, B, C или J1-J9.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Тип физического движения.
    /// </summary>
    public AxisMotionType MotionType { get; }

    /// <summary>
    /// Минимальное разрешённое положение.
    /// мм для Linear, градусы для Rotary.
    /// </summary>
    public double? MinimumPosition { get; }

    /// <summary>
    /// Максимальное разрешённое положение.
    /// мм для Linear, градусы для Rotary.
    /// </summary>
    public double? MaximumPosition { get; }

    /// <summary>
    /// Количество шагов на единицу перемещения.
    /// </summary>
    public double? StepsPerUnit { get; }

    /// <summary>
    /// Максимальная скорость.
    /// мм/мин или град/мин.
    /// </summary>
    public double? MaximumVelocity { get; }

    /// <summary>
    /// Максимальное ускорение.
    /// мм/с² или град/с².
    /// </summary>
    public double? MaximumAcceleration { get; }

    /// <summary>
    /// Совместимость со старой моделью.
    /// </summary>
    [JsonIgnore]
    public double? StepsPerMillimeter =>
        MotionType == AxisMotionType.Linear ? StepsPerUnit : null;

    [JsonConstructor]
    public AxisConfiguration(
        string name,
        AxisMotionType motionType = AxisMotionType.Linear,
        double? minimumPosition = null,
        double? maximumPosition = null,
        double? stepsPerUnit = null,
        double? maximumVelocity = null,
        double? maximumAcceleration = null)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Axis name cannot be empty.");

        name = name.Trim().ToUpperInvariant();

        bool validName =
            "XYZABC".Contains(name) ||
            (name.Length == 2 &&
             name[0] == 'J' &&
             name[1] >= '1' &&
             name[1] <= '9');

        if (!validName)
            throw new ArgumentException("Unsupported axis name.");

        if (!Enum.IsDefined(motionType))
            throw new ArgumentException("Unsupported axis motion type.");

        if (minimumPosition.HasValue &&
            maximumPosition.HasValue &&
            minimumPosition.Value >= maximumPosition.Value)
        {
            throw new ArgumentException(
                "Minimum position must be less than maximum position.");
        }

        ValidatePositive(stepsPerUnit, "Steps per unit");
        ValidatePositive(maximumVelocity, "Maximum velocity");
        ValidatePositive(maximumAcceleration, "Maximum acceleration");

        ValidateFinite(minimumPosition, "Minimum position");
        ValidateFinite(maximumPosition, "Maximum position");

        Name = name;
        MotionType = motionType;
        MinimumPosition = minimumPosition;
        MaximumPosition = maximumPosition;
        StepsPerUnit = stepsPerUnit;
        MaximumVelocity = maximumVelocity;
        MaximumAcceleration = maximumAcceleration;
    }

    /// <summary>
    /// Проверяет, что заданное значение положительное и конечное.
    /// </summary>
    private static void ValidatePositive(double? value, string parameter)
    {
        if (value.HasValue &&
            (!double.IsFinite(value.Value) || value.Value <= 0))
        {
            throw new ArgumentException(
                $"{parameter} must be a positive finite number.");
        }
    }

    /// <summary>
    /// Проверяет, что заданное значение является конечным.
    /// </summary>
    private static void ValidateFinite(double? value, string parameter)
    {
        if (value.HasValue && !double.IsFinite(value.Value))
        {
            throw new ArgumentException(
                $"{parameter} must be finite.");
        }
    }
}