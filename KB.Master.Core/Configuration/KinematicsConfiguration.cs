using System.Text.Json.Serialization;

namespace KB.Master.Core.Configuration;

/// <summary>
/// Конфигурация кинематической структуры оборудования.
/// </summary>
public sealed class KinematicsConfiguration
{
    /// <summary>
    /// Тип кинематической системы.
    /// </summary>
    public KinematicsType Type { get; }

    /// <summary>
    /// Названия осей, участвующих в кинематике.
    /// Например: X, Y, Z или J1, J2, J3.
    /// </summary>
    public IReadOnlyList<string> AxisNames { get; }

    /// <summary>
    /// Конфигурация кинематики оборудования.
    /// </summary>
    [JsonConstructor]
    public KinematicsConfiguration(
        KinematicsType type,
        IReadOnlyList<string> axisNames)
    {
        if (!Enum.IsDefined(type))
            throw new ArgumentException("Unsupported kinematics type.");

        ArgumentNullException.ThrowIfNull(axisNames);

        if (axisNames.Count == 0)
            throw new ArgumentException(
                "At least one axis must be specified.");

        var normalizedNames = axisNames
            .Select(name =>
            {
                if (string.IsNullOrWhiteSpace(name))
                    throw new ArgumentException("Axis name cannot be empty.");

                return name.Trim().ToUpperInvariant();
            })
            .ToList();

        if (normalizedNames.Distinct().Count() != normalizedNames.Count)
            throw new ArgumentException(
                "Duplicate axis names are not allowed.");

        Type = type;
        AxisNames = normalizedNames.AsReadOnly();
    }
}