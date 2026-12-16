namespace KB.Master.Core.Identity;

/// <summary>
/// Уникальный идентификатор оборудования.
/// </summary>
public readonly record struct DeviceId
{
    public string Value { get; }

    public DeviceId(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Device ID cannot be empty.");

        Value = value.Trim().ToUpperInvariant();
    }

    public override string ToString() => Value;
}