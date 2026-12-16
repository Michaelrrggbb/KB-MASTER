using KB.Master.Core.Identity;
namespace KB.Master.Core.Devices;
/// <summary>
/// Базовая модель оборудования KB MASTER.
/// Хранит рабочее состояние отдельно от состояния связи.
/// </summary>
public sealed class Device
{
    // Защищает все изменяемые поля от одновременного доступа
    // со стороны монитора, менеджера подключений и других потоков.
    private readonly object _sync = new();
    private string _name;
    private DeviceState _state;
    private DeviceConnectionState _connectionState;
    private DateTimeOffset? _lastSeen;
    public DeviceId Id { get; }
    public string Name
    {
        get
        {
            lock (_sync)
                return _name;
        }
    }
    /// <summary>
    /// Рабочее состояние оборудования.
    /// Не зависит от состояния физической связи.
    /// </summary>
    public DeviceState State
    {
        get
        {
            lock (_sync)
                return _state;
        }
    }
    /// <summary>
    /// Состояние канала связи с оборудованием.
    /// </summary>
    public DeviceConnectionState ConnectionState
    {
        get
        {
            lock (_sync)
                return _connectionState;
        }
    }
    /// <summary>
    /// Время последнего успешного обмена с устройством.
    /// </summary>
    public DateTimeOffset? LastSeen
    {
        get
        {
            lock (_sync)
                return _lastSeen;
        }
    }
    public Device(DeviceId id, string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException(
            "Device name cannot be empty.",
            nameof(name));
        Id = id;
        _name = name;
        _state = DeviceState.Unknown;
        _connectionState = DeviceConnectionState.Unknown;
    }
    /// <summary>
    /// Обновляет рабочее состояние оборудования.
    /// </summary>
    public void UpdateState(DeviceState newState)
    {
        lock (_sync)
        {
            _state = newState;
        }
    }
    /// <summary>
    /// Регистрирует успешный обмен с устройством.
    ///
    /// Возвращает Connected при первом подключении,
    /// Reconnected при восстановлении связи,
    /// None при обычном heartbeat.
    /// </summary>
    public DeviceConnectionTransition MarkSeen(
    DateTimeOffset? timestamp = null)
    {
        lock (_sync)
        {
            DeviceConnectionTransition transition =
            _connectionState switch
            {
                DeviceConnectionState.Unknown =>
    DeviceConnectionTransition.Connected,
                DeviceConnectionState.Disconnected =>
    DeviceConnectionTransition.Reconnected,
                DeviceConnectionState.Connected =>
    DeviceConnectionTransition.None,
                _ => DeviceConnectionTransition.None
            };
            // Каждый успешный обмен обновляет время последнего ответа.
            _lastSeen = timestamp ?? DateTimeOffset.UtcNow;
            _connectionState = DeviceConnectionState.Connected;
            return transition;
        }
    }
    /// <summary>
    /// Регистрирует потерю связи.
    ///
    /// Возвращает Disconnected только при реальном переходе
    /// из Connected в Disconnected.
    /// Повторное обнаружение потери связи не создаёт событие.
    /// </summary>
    public DeviceConnectionTransition MarkConnectionLost()
    {
        lock (_sync)
        {
            if (_connectionState != DeviceConnectionState.Connected)
                return DeviceConnectionTransition.None;
            _connectionState = DeviceConnectionState.Disconnected;
            return DeviceConnectionTransition.Disconnected;
        }
    }
}