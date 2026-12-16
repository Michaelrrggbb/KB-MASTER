namespace KB.Master.Server.Controllers;

/// <summary>
/// Состояние сеанса связи с контроллером.
/// </summary>
public enum ControllerSessionState
{
    Disconnected,
    Connected,
    Faulted
}
