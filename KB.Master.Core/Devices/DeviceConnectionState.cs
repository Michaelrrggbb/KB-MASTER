namespace KB.Master.Core.Devices;

/// <summary>
/// Состояние канала связи с устройством.
/// Не определяет готовность оборудования к работе.
/// </summary>
public enum DeviceConnectionState
{
    Unknown,
    Connected,
    Disconnected
}
