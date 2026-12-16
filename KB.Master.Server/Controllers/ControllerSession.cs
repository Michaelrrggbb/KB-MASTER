using KB.Master.Communication;
using KB.Master.Protocol.Commands;
using KB.Master.Protocol.Messages;
using KB.Master.Protocol.Parsing;

namespace KB.Master.Server.Controllers;

/// <summary>
/// Объединяет транспорт и протокол контроллера.
///
/// Отвечает за:
/// - жизненный цикл сеанса связи;
/// - сборку входящего потока в строки;
/// - разбор сообщений контроллера;
/// - отправку G-code;
/// - отправку realtime-команд;
/// - публикацию событий.
///
/// Не зависит от конкретного контроллера и транспорта.
/// </summary>
public sealed class ControllerSession : IDisposable
{
    // Защищает состояние сессии и подписки на транспорт.
    private readonly object _sync = new();

    // Не допускает одновременной отправки нескольких команд.
    private readonly object _sendSync = new();

    // Гарантирует порядок сборки и обработки входящих строк.
    private readonly object _receiveSync = new();

    private readonly ITransport _transport;
    private readonly LineBuffer _lineBuffer;
    private readonly ControllerMessageParser _parser;
    private readonly ControllerCommandFormatter _formatter;

    private ControllerSessionState _state =
        ControllerSessionState.Disconnected;

    private bool _disposed;

    public ControllerSessionState State
    {
        get
        {
            lock (_sync)
            {
                return _state;
            }
        }
    }

    public event Action<ControllerMessage>? MessageReceived;
    public event Action<ControllerStatus>? StatusReceived;
    public event Action<ControllerSessionState>? StateChanged;
    public event Action<Exception>? CommunicationError;
    public event Action<Exception>? CallbackError;

    public ControllerSession(
        ITransport transport,
        int maximumLineLength = 4096)
    {
        ArgumentNullException.ThrowIfNull(transport);

        _transport = transport;
        _lineBuffer = new LineBuffer(maximumLineLength);
        _parser = new ControllerMessageParser();
        _formatter = new ControllerCommandFormatter();
    }

    /// <summary>
    /// Запускает сессию.
    /// Транспорт к этому моменту должен быть открыт.
    /// </summary>
    public void Start()
    {
        lock (_receiveSync)
        {
            lock (_sync)
            {
                ThrowIfDisposed();

                if (_state != ControllerSessionState.Disconnected)
                {
                    throw new InvalidOperationException(
                        "Сессия уже запущена. Сначала завершите предыдущую сессию.");
                }

                if (!_transport.IsConnected)
                {
                    throw new InvalidOperationException(
                        "Нельзя запустить сессию: транспорт не подключён.");
                }

                _lineBuffer.Reset();

                _transport.DataReceived += OnDataReceived;
                _transport.CommunicationError += OnCommunicationError;
                _transport.CallbackError += OnTransportCallbackError;

                _state = ControllerSessionState.Connected;
            }
        }

        PublishStateChanged(ControllerSessionState.Connected);
    }

    /// <summary>
    /// Отправляет обычную команду G-code.
    /// </summary>
    public void SendGCode(string command)
    {
        string formatted = _formatter.FormatGCode(command);

        SendSafely(() => _transport.SendLine(formatted));
    }

    /// <summary>
    /// Отправляет realtime-команду.
    /// </summary>
    public void SendRealtime(RealtimeCommand command)
    {
        char symbol = _formatter.FormatRealtime(command);

        SendSafely(() => _transport.SendRealtime(symbol));
    }

    /// <summary>
    /// Сериализует отправку и проверяет состояние сессии.
    /// </summary>
    private void SendSafely(Action send)
    {
        lock (_sendSync)
        {
            lock (_sync)
            {
                ThrowIfDisposed();

                if (_state != ControllerSessionState.Connected ||
                    !_transport.IsConnected)
                {
                    throw new InvalidOperationException(
                        "Сессия контроллера не подключена.");
                }
            }

            try
            {
                send();
            }
            catch (Exception ex)
            {
                // При ошибке отправки соединение больше нельзя
                // считать надёжным для дальнейшего управления.
                OnCommunicationError(ex);
                throw;
            }
        }
    }

    /// <summary>
    /// Принимает фрагмент входящего потока.
    ///
    /// Вся обработка выполняется последовательно:
    /// сборка строк, разбор и публикация сообщений.
    /// </summary>
    private void OnDataReceived(string fragment)
    {
        if (string.IsNullOrEmpty(fragment))
        {
            return;
        }

        lock (_receiveSync)
        {
            lock (_sync)
            {
                if (_state != ControllerSessionState.Connected ||
                    _disposed)
                {
                    return;
                }
            }

            IReadOnlyList<string> lines;

            try
            {
                lines = _lineBuffer.Append(fragment);
            }
            catch (Exception ex)
            {
                PublishCallbackError(ex);
                return;
            }

            foreach (string line in lines)
            {
                // После отключения не публикуем оставшиеся
                // сообщения из уже полученного пакета.
                lock (_sync)
                {
                    if (_state != ControllerSessionState.Connected ||
                        _disposed)
                    {
                        return;
                    }
                }

                ProcessLine(line);
            }
        }
    }

    /// <summary>
    /// Разбирает одну завершённую строку контроллера.
    /// </summary>
    private void ProcessLine(string line)
    {
        ControllerMessage message;

        try
        {
            message = _parser.Parse(line);
        }
        catch (Exception ex)
        {
            PublishCallbackError(ex);
            return;
        }

        PublishMessageReceived(message);

        if (message.Kind == ControllerMessageKind.Status &&
            message.Status is not null)
        {
            PublishStatusReceived(message.Status);
        }
    }

    /// <summary>
    /// Обрабатывает транспортную ошибку.
    /// Повторная ошибка не вызывает повторного перехода состояния.
    /// </summary>
    private void OnCommunicationError(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        bool changed = false;

        lock (_sync)
        {
            if (_state == ControllerSessionState.Connected)
            {
                _state = ControllerSessionState.Faulted;
                changed = true;
            }
        }

        if (!changed)
        {
            return;
        }

        PublishCommunicationError(exception);
        PublishStateChanged(ControllerSessionState.Faulted);
    }

    private void OnTransportCallbackError(Exception exception)
    {
        PublishCallbackError(exception);
    }

    /// <summary>
    /// Завершает сессию и закрывает транспорт.
    /// </summary>
    public void Disconnect()
    {
        bool changed;

        // Сначала дожидаемся завершения текущей отправки,
        // затем прекращаем обработку входящих данных.
        lock (_sendSync)
        {
            lock (_receiveSync)
            {
                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    changed =
                        _state != ControllerSessionState.Disconnected;

                    UnsubscribeTransport();

                    _lineBuffer.Reset();
                    _state = ControllerSessionState.Disconnected;
                }
            }
        }

        try
        {
            _transport.Close();
        }
        finally
        {
            if (changed)
            {
                PublishStateChanged(
                    ControllerSessionState.Disconnected);
            }
        }
    }

    private void UnsubscribeTransport()
    {
        _transport.DataReceived -= OnDataReceived;
        _transport.CommunicationError -= OnCommunicationError;
        _transport.CallbackError -= OnTransportCallbackError;
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    private void PublishMessageReceived(ControllerMessage message)
    {
        PublishSafely(MessageReceived, message);
    }

    private void PublishStatusReceived(ControllerStatus status)
    {
        PublishSafely(StatusReceived, status);
    }

    private void PublishStateChanged(ControllerSessionState state)
    {
        PublishSafely(StateChanged, state);
    }

    private void PublishCommunicationError(Exception exception)
    {
        PublishSafely(CommunicationError, exception);
    }

    private void PublishCallbackError(Exception exception)
    {
        PublishSafely(CallbackError, exception);
    }

    /// <summary>
    /// Безопасно вызывает подписчиков события.
    /// Ошибка одного подписчика не мешает остальным.
    /// </summary>
    private void PublishSafely<T>(
        Action<T>? handlers,
        T value)
    {
        if (handlers is null)
        {
            return;
        }

        foreach (Action<T> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(value);
            }
            catch (Exception ex)
            {
                // Ошибки обработчиков ошибок не публикуем повторно.
                if (typeof(T) == typeof(Exception))
                {
                    continue;
                }

                PublishCallbackErrorSafely(ex);
            }
        }
    }

    private void PublishCallbackErrorSafely(Exception exception)
    {
        Action<Exception>? handlers = CallbackError;

        if (handlers is null)
        {
            return;
        }

        foreach (Action<Exception> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(exception);
            }
            catch
            {
                // Исключения обработчиков CallbackError подавляются.
            }
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        bool changed;

        lock (_sendSync)
        {
            lock (_receiveSync)
            {
                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    _disposed = true;

                    changed =
                        _state != ControllerSessionState.Disconnected;

                    UnsubscribeTransport();

                    _lineBuffer.Reset();
                    _state = ControllerSessionState.Disconnected;
                }
            }
        }

        try
        {
            _transport.Close();
        }
        finally
        {
            if (changed)
            {
                PublishStateChanged(
                    ControllerSessionState.Disconnected);
            }

            GC.SuppressFinalize(this);
        }
    }
}
