using KB.Master.Communication;
using KB.Master.Core.Configuration;
using KB.Master.Core.Devices;
using KB.Master.Core.Events;
using KB.Master.Core.Identity;
using KB.Master.Protocol.Commands;
using KB.Master.Protocol.Messages;
namespace KB.Master.Server.Controllers;
/// <summary>
/// Центральный менеджер подключений KB MASTER.
///
/// Отвечает за:
/// - подключение нескольких контроллеров;
/// - создание индивидуальных транспортов и сессий;
/// - привязку сессий к DeviceId;
/// - отправку команд нужному оборудованию;
/// - обработку событий жизненного цикла;
/// - освобождение ресурсов при отключении.
///
/// Ошибка одного подключения не должна затрагивать остальные.
/// </summary>
public sealed class ControllerConnectionManager :
IControllerConnectionManager,
IDisposable
{
    private readonly IDeviceEventPublisher _eventPublisher;
    private readonly object _sync = new();
    private readonly IDeviceConfigurationStore _configurationStore;
    private readonly IDeviceRegistry _deviceRegistry;
    private readonly ITransportFactory _transportFactory;
    // Активные подключения, индексированные по идентификатору оборудования.
    private readonly Dictionary<DeviceId, ConnectionEntry> _connections = [];
    private bool _disposed;
    public ControllerConnectionManager(
    IDeviceConfigurationStore configurationStore,
    IDeviceRegistry deviceRegistry,
    ITransportFactory transportFactory,
    IDeviceEventPublisher eventPublisher)
    {
        ArgumentNullException.ThrowIfNull(configurationStore);
        ArgumentNullException.ThrowIfNull(deviceRegistry);
        ArgumentNullException.ThrowIfNull(transportFactory);
        ArgumentNullException.ThrowIfNull(eventPublisher);
        _configurationStore = configurationStore;
        _deviceRegistry = deviceRegistry;
        _transportFactory = transportFactory;
        _eventPublisher = eventPublisher;
    }
    /// <summary>
    /// Создаёт физическое подключение и запускает протокольную сессию.
    /// </summary>
    public void Connect(DeviceId deviceId)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_connections.ContainsKey(deviceId))
            {
                throw new InvalidOperationException(
                $"Устройство {deviceId} уже подключено.");
            }
            // Загружаем постоянную конфигурацию оборудования.
            DeviceConfiguration? configuration =
            _configurationStore.Get(deviceId.Value);
            if (configuration is null)
            {
                throw new InvalidOperationException(
                $"Конфигурация устройства {deviceId} не найдена.");
            }
            // Ищем устройство в реестре.
            Device? device = _deviceRegistry.Get(deviceId);
            // Если устройства нет, создаём его.
            if (device is null)
            {
                device = new Device(
                deviceId,
                configuration.Name);
                if (!_deviceRegistry.Register(device))
                {
                    device = _deviceRegistry.Get(deviceId);
                    if (device is null)
                    {
                        throw new InvalidOperationException(
                        $"Не удалось зарегистрировать устройство {deviceId}.");
                    }
                }
            }
            ITransport? transport = null;
            ControllerSession? session = null;
            // Флаг штатного завершения подключения.
            // 0 — подключение работает или завершилось аварийно.
            // 1 — менеджер сам инициировал отключение.
            int intentionalShutdown = 0;
            try
            {
                // Фабрика создаёт транспорт и открывает физическое соединение.
                transport = _transportFactory.CreateConnected(configuration);
                // Для каждого станка создаётся собственная сессия.
                session = new ControllerSession(transport);
                // --------------------------------------------------
                // ПОЛУЧЕНИЕ СООБЩЕНИЙ ОТ КОНТРОЛЛЕРА
                // --------------------------------------------------
                session.MessageReceived += _ =>
                {
                    // MarkSeen обновляет LastSeen и возвращает
                    // результат перехода состояния связи.
                    DeviceConnectionTransition transition =
                    device.MarkSeen();
                    switch (transition)
                    {
                        case DeviceConnectionTransition.Connected:
                            _eventPublisher.Publish(
                            new DeviceEvent(
                            device.Id,
                            DeviceEventType.DeviceConnected,
                            "Controller connected."));
                            break;
                        case DeviceConnectionTransition.Reconnected:
                            _eventPublisher.Publish(
                            new DeviceEvent(
                            device.Id,
                            DeviceEventType.DeviceReconnected,
                            "Controller connection restored."));
                            break;
                        case DeviceConnectionTransition.None:
                            // Обычное сообщение. Состояние не изменилось.
                            break;
                    }
                };
                // --------------------------------------------------
                // ИЗМЕНЕНИЕ СОСТОЯНИЯ СЕССИИ
                // --------------------------------------------------
                session.StateChanged += state =>
                {
                    // Обрабатываем только потерю соединения.
                    if (state != ControllerSessionState.Faulted &&
                    state != ControllerSessionState.Disconnected)
                    {
                        return;
                    }
                    // Если отключение инициировал сам менеджер,
                    // аварийное событие публиковать не нужно.
                    if (Volatile.Read(ref intentionalShutdown) != 0)
                    {
                        return;
                    }
                    DeviceConnectionTransition transition =
                    device.MarkConnectionLost();
                    // Публикуем событие только при реальной потере связи.
                    if (transition == DeviceConnectionTransition.Disconnected)
                    {
                        _eventPublisher.Publish(
                        new DeviceEvent(
                        device.Id,
                        DeviceEventType.DeviceDisconnected,
                        "Controller connection lost."));
                    }
                };
                // Запускаем обработку входящих сообщений.
                session.Start();

                // Сохраняем сессию до подписки на аварийную очистку.
                // Это гарантирует, что обработчик сможет найти запись.
                var entry = new ConnectionEntry(
                    deviceId,
                    session,
                    transport,
                    () => Interlocked.Exchange(ref intentionalShutdown, 1));

                _connections.Add(deviceId, entry);

                // При необратимой ошибке сессия удаляется из менеджера,
                // а её транспорт освобождается. Иначе повторный Connect()
                // был бы заблокирован уже неисправной записью.
                session.StateChanged += state =>
                    HandleSessionStateChanged(deviceId, session, state);

                // Проверяем состояние повторно на случай ошибки,
                // возникшей сразу после Start(), до установки подписки.
                if (session.State == ControllerSessionState.Faulted)
                {
                    HandleSessionStateChanged(
                        deviceId,
                        session,
                        ControllerSessionState.Faulted);
                }
            }
            catch
            {
                // Не допускаем ложного аварийного события
                // при очистке неудачного подключения.
                Interlocked.Exchange(ref intentionalShutdown, 1);
                session?.Dispose();
                if (transport is IDisposable disposable)
                {
                    disposable.Dispose();
                }
                throw;
            }
        }
    }
    /// <summary>
    /// Штатно отключает конкретный контроллер.
    /// </summary>
    public bool Disconnect(DeviceId deviceId)
    {
        ConnectionEntry? entry;
        lock (_sync)
        {
            if (_disposed)
            {
                return false;
            }
            if (!_connections.Remove(deviceId, out entry))
            {
                return false;
            }
        }
        // Сначала отмечаем намерение штатно отключить устройство.
        // Это важно сделать ДО закрытия сессии.
        entry.SuppressUnexpectedDisconnect();
        try
        {
            entry.Session.Dispose();
        }
        finally
        {
            try
            {
                if (entry.Transport is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
            finally
            {
                // Обновляем модель состояния связи,
                // но не публикуем аварийное событие.
                Device? device = _deviceRegistry.Get(deviceId);
                device?.MarkConnectionLost();
            }
        }
        return true;
    }
    /// <summary>
    /// Удаляет и освобождает сессию после необратимой транспортной ошибки.
    /// Штатное отключение выполняется вне блокировки словаря.
    /// </summary>
    private void HandleSessionStateChanged(
        DeviceId deviceId,
        ControllerSession session,
        ControllerSessionState state)
    {
        if (state != ControllerSessionState.Faulted)
        {
            return;
        }

        ConnectionEntry? entry;

        lock (_sync)
        {
            if (!_connections.TryGetValue(deviceId, out entry) ||
                !ReferenceEquals(entry.Session, session))
            {
                return;
            }

            _connections.Remove(deviceId);
            entry.SuppressUnexpectedDisconnect();
        }

        // Обработчик может вызываться из callback транспортного потока.
        // Освобождение здесь безопасно: ControllerSession сериализует
        // Dispose с отправкой и приёмом собственными блокировками.
        try
        {
            entry.Session.Dispose();
        }
        catch
        {
            // Состояние уже удалено из менеджера. Ошибка очистки
            // не должна вернуть неисправную сессию в активный список.
        }
        finally
        {
            try
            {
                if (entry.Transport is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
            catch
            {
                // Продолжаем очистку независимо от ошибки транспорта.
            }

            _deviceRegistry.Get(deviceId)?.MarkConnectionLost();
        }
    }

    /// <summary>
    /// Возвращает активную сессию или null.
    /// </summary>
    public ControllerSession? GetSession(DeviceId deviceId)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            return _connections.TryGetValue(
            deviceId,
            out ConnectionEntry? entry)
            ? entry.Session
            : null;
        }
    }
    /// <summary>
    /// Отправляет G-code конкретному станку.
    /// </summary>
    public void SendGCode(DeviceId deviceId, string command)
    {
        ControllerSession session = GetRequiredSession(deviceId);
        session.SendGCode(command);
    }
    /// <summary>
    /// Отправляет realtime-команду конкретному станку.
    /// </summary>
    public void SendRealtime(
    DeviceId deviceId,
    RealtimeCommand command)
    {
        ControllerSession session = GetRequiredSession(deviceId);
        session.SendRealtime(command);
    }
    /// <summary>
    /// Возвращает список активных подключений.
    /// </summary>
    public IReadOnlyCollection<DeviceId> GetConnectedDevices()
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            return _connections.Keys.ToArray();
        }
    }
    /// <summary>
    /// Возвращает активную сессию.
    /// Если подключения нет, выбрасывает исключение.
    /// </summary>
    private ControllerSession GetRequiredSession(DeviceId deviceId)
    {
        lock (_sync)
        {
            ThrowIfDisposed();
            if (!_connections.TryGetValue(
            deviceId,
            out ConnectionEntry? entry))
            {
                throw new InvalidOperationException(
                $"Устройство {deviceId} не подключено.");
            }
            return entry.Session;
        }
    }
    /// <summary>
    /// Проверяет, что менеджер ещё не освобождён.
    /// </summary>
    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    /// <summary>
    /// Закрывает все активные подключения.
    /// Ошибка освобождения одного подключения
    /// не должна мешать закрытию остальных.
    /// </summary>
    public void Dispose()
    {
        ConnectionEntry[] entries;

        lock (_sync)
        {
            if (_disposed)
                return;

            _disposed = true;

            entries = _connections.Values.ToArray();
            _connections.Clear();
        }

        List<Exception> errors = [];

        foreach (ConnectionEntry entry in entries)
        {
            // Отмечаем штатное завершение до закрытия сессии.
            entry.SuppressUnexpectedDisconnect();

            try
            {
                entry.Session.Dispose();
            }
            catch (Exception exception)
            {
                errors.Add(exception);
            }

            try
            {
                if (entry.Transport is IDisposable disposable)
                {
                    disposable.Dispose();
                }
            }
            catch (Exception exception)
            {
                errors.Add(exception);
            }
            finally
            {
                // Обновляем состояние устройства в реестре.
                Device? device = _deviceRegistry.Get(entry.DeviceId);
                device?.MarkConnectionLost();
            }
        }

        GC.SuppressFinalize(this);

        // Сообщаем обо всех ошибках только после попытки
        // освободить каждый ресурс.
        if (errors.Count > 0)
        {
            throw new AggregateException(
                "One or more controller connections could not be disposed.",
                errors);
        }
    }
    /// <summary>
    /// Хранит идентификатор устройства,
    /// сессию, транспорт и механизм штатного отключения.
    /// </summary>
    private sealed record ConnectionEntry(
        DeviceId DeviceId,
        ControllerSession Session,
        ITransport Transport,
        Action SuppressUnexpectedDisconnect);
}