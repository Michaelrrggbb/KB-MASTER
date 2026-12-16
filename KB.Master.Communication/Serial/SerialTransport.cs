using System.IO.Ports;
using System.Text;
using KB.Master.Communication;
namespace KB.Master.Communication.Serial;
/// <summary>
/// Транспортный уровень KB MASTER для последовательного порта.
///
/// Отвечает исключительно за передачу байтов и преобразование
/// их в ASCII-текст. Не знает о G-code и протоколе контроллера.
///
/// Гарантии:
/// - операции с SerialPort синхронизированы;
/// - входящие фрагменты публикуются последовательно;
/// - отправка строки и realtime-символа не перемешивается;
/// - ошибка чтения или записи публикуется как CommunicationError;
/// - исключения внешних обработчиков не ломают транспорт.
/// </summary>
public sealed class SerialTransport : ITransport, IDisposable
{
    // Защищает состояние SerialPort и операции чтения/записи.
    private readonly object _sync = new();
    // Гарантирует последовательную публикацию входящих фрагментов.
    // Внешние обработчики вызываются под этой блокировкой,
    // но не под _sync.
    private readonly object _receiveSync = new();
    private SerialPort? _serialPort;
    private bool _disposed;
    public event Action<string>? DataReceived;
    public event Action<Exception>? CommunicationError;
    public event Action<Exception>? CallbackError;
    /// <inheritdoc />
    public bool IsConnected
    {
        get
        {
            lock (_sync)
            {
                return _serialPort?.IsOpen == true;
            }
        }
    }
    /// <summary>
    /// Открывает последовательный порт.
    /// </summary>
    public void Open(string portName, int baudRate = 115200)
    {
        if (string.IsNullOrWhiteSpace(portName))
        {
            throw new ArgumentException(
            "Не указано имя последовательного порта.",
            nameof(portName));
        }
        if (baudRate <= 0)
        {
            throw new ArgumentOutOfRangeException(
            nameof(baudRate),
            "Скорость передачи должна быть положительной.");
        }
        lock (_sync)
        {
            ThrowIfDisposed();
            if (_serialPort?.IsOpen == true)
            {
                throw new InvalidOperationException(
                "Последовательный порт уже открыт.");
            }
            ClosePortLocked();
            var port = new SerialPort(
            portName,
            baudRate,
            Parity.None,
            8,
            StopBits.One)
            {
                Encoding = Encoding.ASCII,
                NewLine = "\n",
                ReadTimeout = 500,
                WriteTimeout = 1000
            };
            _serialPort = port;
            port.DataReceived += OnSerialDataReceived;
            try
            {
                port.Open();
            }
            catch
            {
                _serialPort = null;
                port.DataReceived -= OnSerialDataReceived;
                port.Dispose();
                throw;
            }
        }
    }
    /// <inheritdoc />
    public void SendLine(string line)
    {
        ValidateLine(line);
        try
        {
            lock (_sync)
            {
                ThrowIfDisconnected();
                // WriteLine добавляет NewLine, заданный при открытии порта.
                _serialPort!.WriteLine(line);
            }
        }
        catch (Exception ex) when (IsTransportException(ex))
        {
            PublishCommunicationError(ex);
            throw;
        }
    }
    /// <inheritdoc />
    public void SendRealtime(char symbol)
    {
        if (symbol > 127 || char.IsControl(symbol))
        {
            throw new ArgumentException(
            "Realtime-символ должен быть печатным ASCII-символом.",
            nameof(symbol));
        }
        try
        {
            lock (_sync)
            {
                ThrowIfDisconnected();
                // Realtime-команда передаётся без перевода строки.
                _serialPort!.Write(symbol.ToString());
            }
        }
        catch (Exception ex) when (IsTransportException(ex))
        {
            PublishCommunicationError(ex);
            throw;
        }
    }
    /// <summary>
    /// Совместимость со старым интерфейсом.
    /// </summary>
    public void SendCommand(string command)
    {
        SendLine(command);
    }
    /// <summary>
    /// Обработчик поступления данных от SerialPort.
    ///
    /// Блокировка _receiveSync охватывает чтение и публикацию.
    /// Поэтому два параллельных события не смогут поменять
    /// местами фрагменты входящего потока.
    /// </summary>
    private void OnSerialDataReceived(
    object sender,
    SerialDataReceivedEventArgs e)
    {
        lock (_receiveSync)
        {
            string received;
            try
            {
                lock (_sync)
                {
                    // Игнорируем запоздавшее событие от старого порта.
                    if (!ReferenceEquals(sender, _serialPort))
                    {
                        return;
                    }
                    SerialPort? port = _serialPort;
                    if (port?.IsOpen != true)
                    {
                        return;
                    }
                    received = port.ReadExisting();
                }
            }
            catch (Exception ex)
            {
                PublishCommunicationError(ex);
                return;
            }
            if (!string.IsNullOrEmpty(received))
            {
                PublishDataReceived(received);
            }
        }
    }
    private static void ValidateLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            throw new ArgumentException(
            "Отправляемая строка не может быть пустой.",
            nameof(line));
        }
        if (line.Contains('\r') || line.Contains('\n'))
        {
            throw new ArgumentException(
            "Строка не должна содержать символы перевода строки.",
            nameof(line));
        }
    }
    private static bool IsTransportException(Exception exception)
    {
        return exception is IOException
        or InvalidOperationException
        or ObjectDisposedException
        or TimeoutException
        or UnauthorizedAccessException;
    }
    private void PublishDataReceived(string data)
    {
        Action<string>? handlers = DataReceived;
        if (handlers is null)
        {
            return;
        }
        foreach (Action<string> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(data);
            }
            catch (Exception ex)
            {
                PublishCallbackError(ex);
            }
        }
    }
    private void PublishCommunicationError(Exception exception)
    {
        Action<Exception>? handlers = CommunicationError;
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
                // Не допускаем рекурсивных ошибок.
            }
        }
    }
    private void PublishCallbackError(Exception exception)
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
                // Ошибки обработчиков CallbackError подавляются.
            }
        }
    }
    /// <inheritdoc />
    public void Close()
    {
        lock (_sync)
        {
            ClosePortLocked();
        }
    }
    /// <summary>
    /// Закрывает и освобождает порт.
    /// Вызывается только при удержании _sync.
    /// </summary>
    private void ClosePortLocked()
    {
        SerialPort? port = _serialPort;
        if (port is null)
        {
            return;
        }
        // Сразу запрещаем дальнейшее использование экземпляра.
        _serialPort = null;
        port.DataReceived -= OnSerialDataReceived;
        try
        {
            if (port.IsOpen)
            {
                port.Close();
            }
        }
        finally
        {
            port.Dispose();
        }
    }
    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
    private void ThrowIfDisconnected()
    {
        ThrowIfDisposed();
        if (_serialPort?.IsOpen != true)
        {
            throw new InvalidOperationException(
            "Последовательный порт не открыт.");
        }
    }
    /// <inheritdoc />
    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            ClosePortLocked();
        }
        GC.SuppressFinalize(this);
    }
}