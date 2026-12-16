using System.Text.Json.Serialization;

namespace KB.Master.Core.Configuration;

/// <summary>
/// Полная постоянная конфигурация оборудования.
/// Содержит параметры подключения, контроллер,
/// физические оси и кинематическую структуру.
/// </summary>
public sealed class DeviceConfiguration
{
    /// <summary>
    /// Уникальный идентификатор оборудования.
    /// Например: KB-VM18L или KB-CNC-001.
    /// </summary>
    public string DeviceId { get; }

    /// <summary>
    /// Отображаемое название оборудования.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Тип установленного контроллера.
    /// </summary>
    public ControllerType Controller { get; }

    /// <summary>
    /// Способ связи с контроллером.
    /// </summary>
    public CommunicationTransport Transport { get; }

    /// <summary>
    /// COM-порт или IP-адрес контроллера.
    /// </summary>
    public string ConnectionAddress { get; }

    /// <summary>
    /// Скорость последовательного соединения.
    /// Для TCP не используется.
    /// </summary>
    public int BaudRate { get; }

    /// <summary>
    /// Физические управляемые оси оборудования.
    /// </summary>
    public IReadOnlyList<AxisConfiguration> Axes { get; }

    /// <summary>
    /// Кинематическая структура оборудования.
    /// </summary>
    public KinematicsConfiguration Kinematics { get; }

    [JsonConstructor]
    public DeviceConfiguration(
        string deviceId,
        string name,
        ControllerType controller,
        CommunicationTransport transport,
        string connectionAddress,
        int baudRate,
        IReadOnlyList<AxisConfiguration> axes,
        KinematicsConfiguration kinematics)
    {
        if (string.IsNullOrWhiteSpace(deviceId))
            throw new ArgumentException("Device ID cannot be empty.");

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Device name cannot be empty.");

        if (string.IsNullOrWhiteSpace(connectionAddress))
            throw new ArgumentException("Connection address cannot be empty.");

        if (!Enum.IsDefined(controller))
            throw new ArgumentException("Unsupported controller type.");

        if (!Enum.IsDefined(transport))
            throw new ArgumentException("Unsupported communication transport.");

        if (baudRate <= 0)
            throw new ArgumentException("Baud rate must be positive.");

        ArgumentNullException.ThrowIfNull(axes);
        ArgumentNullException.ThrowIfNull(kinematics);

        var axisList = axes.ToArray();

        if (axisList.Length == 0)
            throw new ArgumentException("At least one axis is required.");

        if (axisList.Any(axis => axis is null))
            throw new ArgumentException("Axis configuration cannot be null.");

        // Проверяем уникальность физических осей.
        if (axisList.Select(axis => axis.Name).Distinct().Count()
            != axisList.Length)
        {
            throw new ArgumentException(
                "Duplicate axis names are not allowed.");
        }

        // Получаем имена всех физических осей.
        var physicalAxisNames = axisList
            .Select(axis => axis.Name)
            .ToHashSet();

        // Проверяем, что кинематика использует существующие оси.
        foreach (string axisName in kinematics.AxisNames)
        {
            if (!physicalAxisNames.Contains(axisName))
            {
                throw new ArgumentException(
                    $"Kinematics references undefined axis: {axisName}.");
            }
        }

        DeviceId = deviceId.Trim().ToUpperInvariant();
        Name = name.Trim();
        Controller = controller;
        Transport = transport;
        ConnectionAddress = connectionAddress.Trim();
        BaudRate = baudRate;
        Axes = Array.AsReadOnly(axisList);
        Kinematics = kinematics;
    }
}