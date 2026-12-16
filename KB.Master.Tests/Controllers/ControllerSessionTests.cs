using KB.Master.Protocol.Commands;
using KB.Master.Protocol.Messages;
using KB.Master.Server.Controllers;

namespace KB.Master.Tests.Controllers;

/// <summary>
/// Проверки взаимодействия ControllerSession
/// с транспортом и протоколом.
/// </summary>
public sealed class ControllerSessionTests
{
    private static (
        FakeTransport Transport,
        ControllerSession Session) CreateConnectedSession()
    {
        var transport = new FakeTransport();
        transport.Connect();

        var session = new ControllerSession(transport);
        session.Start();

        return (transport, session);
    }

    [Fact]
    public void Start_Should_Require_Connected_Transport()
    {
        // Arrange
        var transport = new FakeTransport();
        using var session = new ControllerSession(transport);

        // Act + Assert
        Assert.Throws<InvalidOperationException>(
            () => session.Start());

        Assert.Equal(
            ControllerSessionState.Disconnected,
            session.State);
    }

    [Fact]
    public void Start_Should_Set_Connected_State()
    {
        // Arrange
        var transport = new FakeTransport();
        transport.Connect();

        using var session = new ControllerSession(transport);

        // Act
        session.Start();

        // Assert
        Assert.Equal(
            ControllerSessionState.Connected,
            session.State);
    }

    [Fact]
    public void Receive_Should_Assemble_Fragmented_Message()
    {
        // Arrange
        var (transport, session) = CreateConnectedSession();

        using (session)
        {
            ControllerMessage? received = null;

            session.MessageReceived += message =>
                received = message;

            // Act
            transport.Emit("STATE:Re");
            transport.Emit("ady X:10");
            transport.Emit(" Y:20\n");

            // Assert
            Assert.NotNull(received);
            Assert.Equal(
                ControllerMessageKind.Status,
                received.Kind);

            Assert.Equal("Ready", received.Status!.State);
            Assert.Equal(10, received.Status.X);
            Assert.Equal(20, received.Status.Y);
        }
    }

    [Fact]
    public void Receive_Should_Process_Multiple_Messages()
    {
        // Arrange
        var (transport, session) = CreateConnectedSession();

        using (session)
        {
            var received = new List<ControllerMessage>();

            session.MessageReceived += received.Add;

            // Act
            transport.Emit("ok\n");
            transport.Emit("info: Controller ready\n");
            transport.Emit("error: Test error\n");

            // Assert
            Assert.Equal(3, received.Count);

            Assert.Equal(
                ControllerMessageKind.Acknowledgement,
                received[0].Kind);

            Assert.Equal(
                ControllerMessageKind.Information,
                received[1].Kind);

            Assert.Equal(
                ControllerMessageKind.Error,
                received[2].Kind);
        }
    }

    [Fact]
    public void Receive_Should_Publish_Status_Event()
    {
        // Arrange
        var (transport, session) = CreateConnectedSession();

        using (session)
        {
            ControllerStatus? receivedStatus = null;

            session.StatusReceived += status =>
                receivedStatus = status;

            // Act
            transport.Emit("STATE:Ready X:15.5 Y:20 Z:5\n");

            // Assert
            Assert.NotNull(receivedStatus);
            Assert.Equal("Ready", receivedStatus.State);
            Assert.Equal(15.5, receivedStatus.X);
            Assert.Equal(20, receivedStatus.Y);
            Assert.Equal(5, receivedStatus.Z);
        }
    }

    [Fact]
    public void SendGCode_Should_Use_Formatted_Line()
    {
        // Arrange
        var (transport, session) = CreateConnectedSession();

        using (session)
        {
            // Act
            session.SendGCode("  G1 X10 Y20 F100  ");

            //ert
            Assert.Equal(
                "G1 X10 Y20 F100",
                Assert.Single(transport.SentLines));
        }
    }


    [Fact]
    public void SendGCode_Should_Allow_ReadOnly_M114_Query()
    {
        // Arrange
        var (transport, session) = CreateConnectedSession();

        using (session)
        {
            // Act: M114 is a read-only position query, not a motion command.
            session.SendGCode("M114");

            // Assert
            Assert.Equal("M114", Assert.Single(transport.SentLines));
        }
    }

    [Fact]
    public void SendRealtime_Should_Send_Correct_Symbol()
    {
        // Arrange
        var (transport, session) = CreateConnectedSession();

        using (session)
        {
            // Act
            session.SendRealtime(RealtimeCommand.Pause);
            session.SendRealtime(RealtimeCommand.Resume);
            session.SendRealtime(RealtimeCommand.QueryStatus);

            // Assert
            Assert.Equal(
                new[] { '!', '~', '?' },
                transport.SentRealtime);
        }
    }

    [Fact]
    public void SendGCode_Should_Reject_Invalid_Command()
    {
        // Arrange
        var (transport, session) = CreateConnectedSession();

        using (session)
        {
            // Act + Assert
            Assert.Throws<ArgumentException>(
                () => session.SendGCode(""));

            Assert.Empty(transport.SentLines);
        }
    }

    [Fact]
    public void Disconnect_Should_Close_Transport()
    {
        // Arrange
        var (transport, session) = CreateConnectedSession();

        // Act
        session.Disconnect();

        // Assert
        Assert.False(transport.IsConnected);

        Assert.Equal(
            ControllerSessionState.Disconnected,
            session.State);

        session.Dispose();
    }

    [Fact]
    public void Receive_Should_Not_Process_Data_After_Disconnect()
    {
        // Arrange
        var (transport, session) = CreateConnectedSession();

        using (session)
        {
            int receivedCount = 0;

            session.MessageReceived += _ =>
                receivedCount++;

            // Act
            session.Disconnect();
            transport.Emit("ok\n");

            // Assert
            Assert.Equal(0, receivedCount);
        }
    }

    [Fact]
    public void CommunicationError_Should_Set_Faulted_State()
    {
        // Arrange
        var (transport, session) = CreateConnectedSession();

        using (session)
        {
            Exception? receivedException = null;

            session.CommunicationError += exception =>
                receivedException = exception;

            // Act
            transport.EmitCommunicationError(
                new IOException("Virtual connection failure."));

            // Assert
            Assert.NotNull(receivedException);

            Assert.Equal(
                ControllerSessionState.Faulted,
                session.State);
        }
    }

    [Fact]
    public void MessageHandler_Exception_Should_Not_Break_Other_Handlers()
    {
        // Arrange
        var (transport, session) = CreateConnectedSession();

        using (session)
        {
            int successfulHandlerCalls = 0;
            int callbackErrors = 0;

            session.MessageReceived += _ =>
                throw new InvalidOperationException("Test callback error.");

            session.MessageReceived += _ =>
                successfulHandlerCalls++;

            session.CallbackError += _ =>
                callbackErrors++;

            // Act
            transport.Emit("ok\n");

            // Assert
            Assert.Equal(1, successfulHandlerCalls);
            Assert.Equal(1, callbackErrors);
        }
    }
}
