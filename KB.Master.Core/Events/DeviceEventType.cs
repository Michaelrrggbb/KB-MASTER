namespace KB.Master.Core.Events;

/// <summary>
/// Типы событий, которые могут возникать в KB MASTER.
///
/// Событие — это информация о том, что уже произошло.
/// Например: станок подключился, отключился или изменил состояние.
///
/// Важно: событие само по себе не является командой управления.
/// </summary>
public enum DeviceEventType
{
    /// <summary>
    /// Оборудование зарегистрировано в системе.
    /// </summary>
    DeviceRegistered,

    /// <summary>
    /// Установлено первоначальное соединение с оборудованием.
    /// </summary>
    DeviceConnected,

    /// <summary>
    /// Соединение с оборудованием потеряно.
    /// </summary>
    DeviceDisconnected,

    /// <summary>
    /// Соединение восстановлено после потери связи.
    /// </summary>
    DeviceReconnected,

    /// <summary>
    /// Изменилось рабочее состояние оборудования.
    /// Например: Ready → Busy.
    /// </summary>
    DeviceStateChanged,

    /// <summary>
    /// Оборудование сообщило об аварийном событии.
    /// </summary>
    DeviceAlarm
}