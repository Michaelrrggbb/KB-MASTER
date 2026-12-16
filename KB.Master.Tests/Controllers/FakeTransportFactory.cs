using System;
using System.Collections.Generic;
using System.IO;
using KB.Master.Core.Configuration;
using KB.Master.Server.Controllers;

namespace KB.Master.Tests.Controllers;

/// <summary>
/// Тестовая фабрика транспортов.
/// Создаёт виртуальные подключения вместо реальных COM-портов.
/// Позволяет проверять несколько контроллеров одновременно.
/// </summary>
internal sealed class FakeTransportFactory : ITransportFactory
{
    private readonly Dictionary<string, FakeTransport> _transports = new();

    /// <summary>
    /// Адрес, для которого нужно искусственно вызвать ошибку подключения.
    /// Например, COM-FAIL.
    /// </summary>
    public string? FailingAddress { get; set; }

    /// <summary>
    /// Создаёт и сохраняет виртуальный транспорт.
    /// </summary>
    public FakeTransport GetTransport(string deviceId)
    {
        if (!_transports.TryGetValue(
                deviceId.Trim().ToUpperInvariant(),
                out var transport))
        {
            throw new KeyNotFoundException(
                $"Transport for device {deviceId} was not created.");
        }

        return transport;
    }

    /// <summary>
    /// Создаёт подключённый виртуальный транспорт.
    /// </summary>
    public KB.Master.Communication.ITransport CreateConnected(
        DeviceConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (configuration.ConnectionAddress == FailingAddress)
        {
            throw new IOException(
                $"Simulated connection failure: {FailingAddress}");
        }

        var transport = new FakeTransport();

        transport.Connect();

        _transports.Add(configuration.DeviceId, transport);

        return transport;
    }
}