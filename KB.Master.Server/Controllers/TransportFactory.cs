using KB.Master.Communication;
using KB.Master.Communication.Serial;
using KB.Master.Core.Configuration;

namespace KB.Master.Server.Controllers;

/// <summary>
/// Фабрика физических каналов связи.
/// На первом этапе реализован последовательный транспорт.
/// </summary>
public sealed class TransportFactory : ITransportFactory
{
    public ITransport CreateConnected(DeviceConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        // Пока поддерживаем только последовательный порт.
        if (configuration.Transport != CommunicationTransport.Serial)
        {
            throw new NotSupportedException(
                $"Транспорт {configuration.Transport} пока не реализован.");
        }

        // PLC545 не должен случайно подключаться
        // через G-code-сессию.
        if (configuration.Controller == ControllerType.Plc545)
        {
            throw new NotSupportedException(
                "PLC545 требует отдельного протокола управления.");
        }

        var transport = new SerialTransport();

        try
        {
            // Открываем физический COM-порт.
            transport.Open(
                configuration.ConnectionAddress,
                configuration.BaudRate);

            return transport;
        }
        catch
        {
            // Если открытие не удалось, освобождаем ресурсы.
            transport.Dispose();
            throw;
        }
    }
}