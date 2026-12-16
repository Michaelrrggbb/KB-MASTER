namespace KB.Master.Core.Configuration;

/// <summary>
/// Тип физического движения управляемой оси.
/// </summary>
public enum AxisMotionType
{
    /// <summary>
    /// Линейное перемещение в миллиметрах.
    /// </summary>
    Linear,

    /// <summary>
    /// Вращательное перемещение в градусах.
    /// </summary>
    Rotary
}