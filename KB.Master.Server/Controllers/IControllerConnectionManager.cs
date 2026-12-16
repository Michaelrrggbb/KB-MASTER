using KB.Master.Core.Identity;
using KB.Master.Protocol.Commands;
using KB.Master.Protocol.Messages;

namespace KB.Master.Server.Controllers;

/// <summary>
/// Управляет подключениями физических контроллеров.
/// Каждое оборудование идентифицируется через DeviceId.
/// </summary>
public interface IControllerConnectionManager
{
    /// <summary>
    /// Подключает оборудование по сохранённой конфигурации.
    /// </summary>
    void Connect(DeviceId deviceId);

    /// <summary>
    /// Отключает оборудование.
    /// </summary>
    bool Disconnect(DeviceId deviceId);

    /// <summary>
    /// Возвращает сессию подключённого контроллера.
    /// </summary>
    ControllerSession? GetSession(DeviceId deviceId);

    /// <summary>
    /// Отправляет G-code конкретному контроллеру.
    /// </summary>
    void SendGCode(DeviceId deviceId, string command);

    /// <summary>
    /// Отправляет realtime-команду.
    /// </summary>
    void SendRealtime(DeviceId deviceId, RealtimeCommand command);

    /// <summary>
    /// Возвращает идентификаторы устройств с активными сессиями.
    /// </summary>
    IReadOnlyCollection<DeviceId> GetConnectedDevices();
}