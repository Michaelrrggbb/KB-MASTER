using KB.Master.Communication;
using KB.Master.Core.Configuration;

namespace KB.Master.Server.Controllers;

/// <summary>
/// Создаёт и открывает транспорт для конкретного оборудования.
/// Менеджер подключений не должен знать подробности COM-портов.
/// </summary>
public interface ITransportFactory
{
    /// <summary>
    /// Создаёт транспорт и устанавливает физическое соединение.
    /// При ошибке подключения выбрасывает исключение.
    /// </summary>
    ITransport CreateConnected(DeviceConfiguration configuration);
}