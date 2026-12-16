namespace KB.Master.Core.Devices;

/// <summary>
/// Состояния оборудования.
/// </summary>
public enum DeviceState
{
    Unknown,
    Offline,
    Connecting,
    Ready,
    Busy,
    Warning,
    Fault,
    EmergencyStopped
}