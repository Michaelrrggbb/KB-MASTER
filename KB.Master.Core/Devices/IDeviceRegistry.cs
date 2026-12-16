using KB.Master.Core.Identity;

namespace KB.Master.Core.Devices;

/// <summary>
/// Контракт реестра оборудования KB MASTER.
/// Определяет операции регистрации и поиска устройств.
/// </summary>
public interface IDeviceRegistry
{
    /// <summary>
    /// Регистрирует новое устройство.
    /// Возвращает false, если устройство с таким ID уже существует.
    /// </summary>
    bool Register(Device device);

    /// <summary>
    /// Находит устройство по уникальному ID.
    /// </summary>
    Device? Get(DeviceId id);

    /// <summary>
    /// Возвращает список всех зарегистрированных устройств.
    /// </summary>
    IReadOnlyCollection<Device> GetAll();

    /// <summary>
    /// Удаляет устройство из реестра.
    /// </summary>
    bool Remove(DeviceId id);
}