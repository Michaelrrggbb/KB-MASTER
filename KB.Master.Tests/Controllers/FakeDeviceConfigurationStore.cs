using KB.Master.Core.Configuration;

namespace KB.Master.Tests.Controllers;

/// <summary>
/// Временное хранилище конфигураций для модульных тестов.
/// Не обращается к диску и не изменяет реальные настройки KB MASTER.
/// </summary>
internal sealed class FakeDeviceConfigurationStore
    : IDeviceConfigurationStore
{
    private readonly Dictionary<string, DeviceConfiguration> _items =
        new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<DeviceConfiguration> GetAll()
    {
        return _items.Values.ToArray();
    }

    public DeviceConfiguration? Get(string deviceId)
    {
        _items.TryGetValue(deviceId, out var configuration);
        return configuration;
    }

    public bool Add(DeviceConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        return _items.TryAdd(
            configuration.DeviceId,
            configuration);
    }

    public bool Update(DeviceConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (!_items.ContainsKey(configuration.DeviceId))
            return false;

        _items[configuration.DeviceId] = configuration;
        return true;
    }

    public bool Remove(string deviceId)
    {
        return _items.Remove(deviceId);
    }
}