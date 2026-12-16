namespace KB.Master.Core.Configuration;

/// <summary>
/// Тип контроллера, установленного на станке.
/// Нужен для выбора подходящего драйвера и протокола.
/// </summary>
public enum ControllerType
{
    /// <summary>
    /// Контроллер с поддержкой G-code.
    /// </summary>
    GenericGCode,

    /// <summary>
    /// Контроллер на базе ESP32 с нашей прошивкой KB CNC.
    /// </summary>
    Esp32GCode,

    /// <summary>
    /// Программируемый контроллер PLC545.
    /// </summary>
    Plc545
}