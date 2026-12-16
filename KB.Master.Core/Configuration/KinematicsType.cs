namespace KB.Master.Core.Configuration;

/// <summary>
/// Тип кинематической структуры оборудования.
/// Определяет способ преобразования координат
/// в физические перемещения осей.
/// </summary>
public enum KinematicsType
{
    /// <summary>
    /// Декартова кинематика XYZ.
    /// </summary>
    Cartesian,

    /// <summary>
    /// Оборудование с поворотными осями.
    /// </summary>
    Rotary,

    /// <summary>
    /// Роботизированная кинематическая система.
    /// </summary>
    Robotic,

    /// <summary>
    /// Комбинированная линейно-поворотная система.
    /// </summary>
    Hybrid
}