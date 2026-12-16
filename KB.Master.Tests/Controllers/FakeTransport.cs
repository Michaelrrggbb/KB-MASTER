using KB.Master.Communication;

namespace KB.Master.Tests.Controllers;

/// <summary>
/// Виртуальный транспорт для автоматических тестов.
///
/// Не использует COM-порт и физическое оборудование.
/// </summary>
internal sealed class FakeTransport : ITransport
{
    public bool IsConnected { get; private set; }

    public List<string> SentLines { get; } = [];

    public List<char> SentRealtime { get; } = [];

    public event Action<string>? DataReceived;

    public event Action<Exception>? CommunicationError;

    public event Action<Exception>? CallbackError;

    public void Connect()
    {
        IsConnected = true;
    }

    public void SendLine(string line)
    {
        if (!IsConnected)
        {
            throw new InvalidOperationException(
                "Виртуальный транспорт не подключён.");
        }

        SentLines.Add(line);
    }

    public void SendRealtime(char symbol)
    {
        if (!IsConnected)
        {
            throw new InvalidOperationException(
                "Виртуальный транспорт не подключён.");
        }

        SentRealtime.Add(symbol);
    }

    public void Emit(string fragment)
    {
        DataReceived?.Invoke(fragment);
    }

    public void EmitCommunicationError(Exception exception)
    {
        CommunicationError?.Invoke(exception);
    }

    public void EmitCallbackError(Exception exception)
    {
        CallbackError?.Invoke(exception);
    }

    public void Close()
    {
        IsConnected = false;
    }
}