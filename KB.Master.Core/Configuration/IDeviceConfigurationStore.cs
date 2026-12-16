namespace KB.Master.Core.Configuration;

/// <summary>
/// Контракт хранилища конфигураций станков.
/// Позволяет получать, добавлять, обновлять и удалять профили.
/// Реализация хранения будет находиться вне Core.
/// </summary>
public interface IDeviceConfigurationStore
{
    /// <summary>
    /// Возвращает все сохранённые конфигурации станков.
    /// </summary>
    IReadOnlyCollection<DeviceConfiguration> GetAll();

    /// <summary>
    /// Находит конфигурацию по ID станка.
    /// Если станок не найден, возвращает null.
    /// </summary>
    DeviceConfiguration? Get(string deviceId);

    /// <summary>
    /// Сохраняет новую конфигурацию.
    /// Возвращает false, если ID уже занят.
    /// </summary>
    bool Add(DeviceConfiguration configuration);

    /// <summary>
    /// Обновляет существующую конфигурацию.
    /// Возвращает false, если станок не найден.
    /// </summary>
    bool Update(DeviceConfiguration configuration);

    /// <summary>
    /// Удаляет конфигурацию по ID.
    /// </summary>
    bool Remove(string deviceId);
}