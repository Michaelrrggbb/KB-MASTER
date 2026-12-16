namespace KB.Master.Core.Devices;

/// <summary>
/// Результат изменения состояния связи устройства.
/// Используется для публикации событий жизненного цикла.
/// </summary>
public enum DeviceConnectionTransition
{
    /// <summary>
    /// Состояние связи не изменилось.
    /// </summary>
    None,

    /// <summary>
    /// Первое успешное подключение.
    /// </summary>
    Connected,

    /// <summary>
    /// Связь восстановлена после потери.
    /// </summary>
    Reconnected,

    /// <summary>
    /// Связь потеряна.
    /// </summary>
    Disconnected
}
