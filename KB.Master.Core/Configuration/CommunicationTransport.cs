namespace KB.Master.Core.Configuration;

/// <summary>
/// Способы связи KB MASTER с контроллерами оборудования.
/// </summary>
public enum CommunicationTransport
{
    /// <summary>
    /// Последовательный порт USB-UART или COM.
    /// </summary>
    Serial,

    /// <summary>
    /// Сетевое соединение TCP/IP.
    /// </summary>
    Tcp
}