using KB.Master.Core.Devices;
using KB.Master.Core.Identity;

namespace KB.Master.Devices;

/// <summary>
/// Реализация реестра оборудования KB MASTER.
/// Хранит зарегистрированные устройства в памяти.
/// </summary>
public sealed class DeviceRegistry : IDeviceRegistry
{
    private readonly Dictionary<DeviceId, Device> _devices = new();

    private readonly object _lock = new();

    /// <summary>
    /// Регистрирует устройство.
    /// Повторная регистрация одного ID запрещена.
    /// </summary>
    public bool Register(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);

        lock (_lock)
        {
            if (_devices.ContainsKey(device.Id))
                return false;

            _devices.Add(device.Id, device);
            return true;
        }
    }

    /// <summary>
    /// Ищет устройство по ID.
    /// </summary>
    public Device? Get(DeviceId id)
    {
        lock (_lock)
        {
            _devices.TryGetValue(id, out Device? device);
            return device;
        }
    }

    /// <summary>
    /// Возвращает копию списка зарегистрированных устройств.
    /// </summary>
    public IReadOnlyCollection<Device> GetAll()
    {
        lock (_lock)
        {
            return _devices.Values.ToArray();
        }
    }

    /// <summary>
    /// Удаляет устройство по ID.
    /// </summary>
    public bool Remove(DeviceId id)
    {
        lock (_lock)
        {
            return _devices.Remove(id);
        }
    }
}