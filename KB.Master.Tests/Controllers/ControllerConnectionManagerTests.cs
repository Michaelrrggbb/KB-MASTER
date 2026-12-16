using System;
using System.IO;
using KB.Master.Core.Configuration;
using KB.Master.Core.Devices;
using KB.Master.Core.Identity;
using KB.Master.Server.Controllers;
using Xunit;
using KB.Master.Devices.Events;

namespace KB.Master.Tests.Controllers;
/// <summary>
/// Проверяет управление подключениями физических CNC-контроллеров.
/// </summary>
public sealed class ControllerConnectionManagerTests
{
    /// <summary>
    /// Проверяет создание сессии после успешного подключения.
    /// </summary>
    [Fact]
    public void Connect_Should_Create_Session()
    {
        var (_, _, factory, manager) =
        CreateManager(CreateConfiguration("KB-001", "COM3"));
        using (manager)
        {
            var id = new DeviceId("KB-001");
            manager.Connect(id);
            Assert.NotNull(manager.GetSession(id));
            Assert.Single(manager.GetConnectedDevices());
            Assert.True(factory.GetTransport("KB-001").IsConnected);
        }
    }
    /// <summary>
    /// Повторное подключение одного устройства запрещено.
    /// </summary>
    [Fact]
    public void Connect_Should_Reject_Duplicate_Connection()
    {
        var (_, _, _, manager) =
        CreateManager(CreateConfiguration("KB-001", "COM3"));
        using (manager)
        {
            var id = new DeviceId("KB-001");
            manager.Connect(id);
            Assert.Throws<InvalidOperationException>(
            () => manager.Connect(id));
            Assert.Single(manager.GetConnectedDevices());
        }
    }
    /// <summary>
    /// Подключение устройства без сохранённой конфигурации невозможно.
    /// </summary>
    [Fact]
    public void Connect_Should_Reject_Missing_Configuration()
    {
        var (_, _, _, manager) = CreateManager();
        using (manager)
        {
            var id = new DeviceId("UNKNOWN");
            Assert.Throws<InvalidOperationException>(
            () => manager.Connect(id));
            Assert.Empty(manager.GetConnectedDevices());
        }
    }
    /// <summary>
    /// Проверяет одновременную работу с несколькими устройствами.
    /// </summary>
    [Fact]
    public void Connect_Should_Support_Multiple_Devices()
    {
        var first = CreateConfiguration("KB-001", "COM3");
        var second = CreateConfiguration("KB-002", "COM4");
        var (_, _, _, manager) =
        CreateManager(first, second);
        using (manager)
        {
            var firstId = new DeviceId("KB-001");
            var secondId = new DeviceId("KB-002");
            manager.Connect(firstId);
            manager.Connect(secondId);
            Assert.NotNull(manager.GetSession(firstId));
            Assert.NotNull(manager.GetSession(secondId));
            Assert.Equal(2, manager.GetConnectedDevices().Count);
        }
    }
    /// <summary>
    /// G-code должен отправляться в выбранный контроллер.
    /// </summary>
    [Fact]
    public void SendGCode_Should_Route_To_Correct_Device()
    {
        var configuration = CreateConfiguration("KB-001", "COM3");
        var (_, _, factory, manager) =
        CreateManager(configuration);
        using (manager)
        {
            var id = new DeviceId("KB-001");
            manager.Connect(id);
            manager.SendGCode(id, "G1 X10 Y20 F500");
            Assert.Contains(
            "G1 X10 Y20 F500",
            factory.GetTransport("KB-001").SentLines);
        }
    }
    /// <summary>
    /// Realtime-команды должны отправляться выбранному контроллеру.
    /// </summary>
    [Fact]
    public void SendRealtime_Should_Route_To_Correct_Device()
    {
        var configuration = CreateConfiguration("KB-001", "COM3");
        var (_, _, factory, manager) =
        CreateManager(configuration);
        using (manager)
        {
            var id = new DeviceId("KB-001");
            manager.Connect(id);
            manager.SendRealtime(id,
            KB.Master.Protocol.Commands.RealtimeCommand.Pause);
            Assert.Contains(
            '!',
            factory.GetTransport("KB-001").SentRealtime);
        }
    }
    /// <summary>
    /// Полученное сообщение подтверждает связь с устройством,
    /// но не меняет его рабочее состояние.
    /// </summary>
    [Fact]
    public void IncomingMessage_Should_Update_Connection_State()
    {
        var configuration = CreateConfiguration("KB-001", "COM3");
        var (_, registry, factory, manager) =
        CreateManager(configuration);
        using (manager)
        {
            var id = new DeviceId("KB-001");
            manager.Connect(id);
            var device = registry.Get(id);
            Assert.NotNull(device);
            Assert.Equal(DeviceConnectionState.Unknown, device.ConnectionState);
            factory.GetTransport("KB-001").Emit("ok\n");
            Assert.Equal(DeviceConnectionState.Connected, device.ConnectionState);
            Assert.Equal(DeviceState.Unknown, device.State);
        }
    }
    /// <summary>
    /// Отключение одного устройства не затрагивает остальные.
    /// </summary>
    [Fact]
    public void Disconnect_Should_Close_Only_Selected_Device()
    {
        var first = CreateConfiguration("KB-001", "COM3");
        var second = CreateConfiguration("KB-002", "COM4");
        var (_, _, factory, manager) =
        CreateManager(first, second);
        using (manager)
        {
            var firstId = new DeviceId("KB-001");
            var secondId = new DeviceId("KB-002");
            manager.Connect(firstId);
            manager.Connect(secondId);
            Assert.True(manager.Disconnect(firstId));
            Assert.False(factory.GetTransport("KB-001").IsConnected);
            Assert.True(factory.GetTransport("KB-002").IsConnected);
            Assert.Null(manager.GetSession(firstId));
            Assert.NotNull(manager.GetSession(secondId));
        }
    }
    /// <summary>
    /// Отключение неизвестного устройства возвращает false.
    /// </summary>
    [Fact]
    public void Disconnect_Should_Return_False_For_Unknown_Device()
    {
        var (_, _, _, manager) = CreateManager();
        using (manager)
        {
            var id = new DeviceId("UNKNOWN");
            Assert.False(manager.Disconnect(id));
        }
    }
    /// <summary>
    /// Ошибка одного подключения не должна нарушать другое.
    /// </summary>
    [Fact]
    public void Connect_Should_Not_Affect_Other_Connections_On_Failure()
    {
        var first = CreateConfiguration("KB-001", "COM3");
        var second = CreateConfiguration("KB-002", "COM-FAIL");
        var (_, _, factory, manager) =
        CreateManager(first, second);
        using (manager)
        {
            var firstId = new DeviceId("KB-001");
            var secondId = new DeviceId("KB-002");
            manager.Connect(firstId);
            factory.FailingAddress = "COM-FAIL";
            Assert.Throws<IOException>(
            () => manager.Connect(secondId));
            Assert.NotNull(manager.GetSession(firstId));
            Assert.Single(manager.GetConnectedDevices());
            Assert.True(factory.GetTransport("KB-001").IsConnected);
        }
    }
    /// <summary>
    /// Dispose должен закрыть все активные соединения.
    /// </summary>
    [Fact]
    public void Dispose_Should_Close_All_Connections()
    {
        var first = CreateConfiguration("KB-001", "COM3");
        var second = CreateConfiguration("KB-002", "COM4");
        var (_, _, factory, manager) =
        CreateManager(first, second);
        manager.Connect(new DeviceId("KB-001"));
        manager.Connect(new DeviceId("KB-002"));
        manager.Dispose();
        Assert.False(factory.GetTransport("KB-001").IsConnected);
        Assert.False(factory.GetTransport("KB-002").IsConnected);
        Assert.Throws<ObjectDisposedException>(
        () => manager.GetConnectedDevices());
    }

    /// <summary>
    /// Неисправная сессия должна удаляться из менеджера,
    /// чтобы оператор мог выполнить новое подключение.
    /// </summary>
    [Fact]
    public void CommunicationError_Should_Remove_And_Close_Faulted_Session()
    {
        var configuration = CreateConfiguration("KB-001", "COM3");
        var (_, _, factory, manager) = CreateManager(configuration);
        using (manager)
        {
            var id = new DeviceId("KB-001");
            manager.Connect(id);
            FakeTransport transport = factory.GetTransport("KB-001");

            transport.EmitCommunicationError(
                new IOException("Simulated transport failure."));

            Assert.Null(manager.GetSession(id));
            Assert.Empty(manager.GetConnectedDevices());
            Assert.False(transport.IsConnected);
        }
    }

    /// <summary>
    /// Создаёт тестовые зависимости менеджера.
    /// </summary>
    private static (
    FakeDeviceConfigurationStore Store,
    KB.Master.Devices.DeviceRegistry Registry,
    FakeTransportFactory Factory,
    ControllerConnectionManager Manager)
    CreateManager(params DeviceConfiguration[] configurations)
    {
        var store = new FakeDeviceConfigurationStore();

        foreach (var configuration in configurations)
        {
            store.Add(configuration);
        }

        var registry = new KB.Master.Devices.DeviceRegistry();
        var factory = new FakeTransportFactory();

        var manager = new ControllerConnectionManager(
            store,
            registry,
            factory,
            new DeviceEventPublisher());

        return (store, registry, factory, manager);
    }
    /// <summary>
    /// Формирует тестовую конфигурацию трёхкоординатного CNC.
    /// </summary>
    private static DeviceConfiguration CreateConfiguration(
    string deviceId,
    string address)
    {
        var axes = new[]
        {
new AxisConfiguration("X", AxisMotionType.Linear),
new AxisConfiguration("Y", AxisMotionType.Linear),
new AxisConfiguration("Z", AxisMotionType.Linear)
};
        var kinematics = new KinematicsConfiguration(
        KinematicsType.Cartesian,
        new[] { "X", "Y", "Z" });
        return new DeviceConfiguration(
        deviceId,
        $"Test CNC {deviceId}",
        ControllerType.Esp32GCode,
        CommunicationTransport.Serial,
        address,
        115200,
        axes,
        kinematics);
    }
}