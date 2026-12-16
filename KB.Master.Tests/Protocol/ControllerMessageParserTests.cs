using KB.Master.Protocol.Messages;
using KB.Master.Protocol.Parsing;

namespace KB.Master.Tests.Protocol;

public sealed class ControllerMessageParserTests
{
    private readonly ControllerMessageParser _parser = new();

    [Fact]
    public void Parse_Should_Recognize_Acknowledgement()
    {
        var message = _parser.Parse("ok");

        Assert.Equal(
            ControllerMessageKind.Acknowledgement,
            message.Kind);
    }

    [Fact]
    public void Parse_Should_Recognize_Error()
    {
        var message = _parser.Parse("error: Invalid G-code");

        Assert.Equal(
            ControllerMessageKind.Error,
            message.Kind);

        Assert.Contains("Invalid G-code", message.Text);
    }

    [Fact]
    public void Parse_Should_Recognize_Alarm()
    {
        var message = _parser.Parse("ALARM: Limit triggered");

        Assert.Equal(
            ControllerMessageKind.Error,
            message.Kind);
    }

    [Fact]
    public void Parse_Should_Read_Status_With_Colon()
    {
        var message = _parser.Parse(
            "STATE:Ready X:10.5 Y:20 Z:-3.2 FEED:120");

        Assert.Equal(
            ControllerMessageKind.Status,
            message.Kind);

        Assert.NotNull(message.Status);

        Assert.Equal("Ready", message.Status.State);
        Assert.Equal(10.5, message.Status.X);
        Assert.Equal(20.0, message.Status.Y);
        Assert.Equal(-3.2, message.Status.Z);
        Assert.Equal(120.0, message.Status.Feed);
    }

    [Fact]
    public void Parse_Should_Read_Status_With_Equals()
    {
        var message = _parser.Parse(
            "STATE=Ready MODE=ABSOLUTE UNITS=MM");

        Assert.Equal(
            ControllerMessageKind.Status,
            message.Kind);

        Assert.Equal("Ready", message.Status!.State);
        Assert.Equal("ABSOLUTE", message.Status.Mode);
        Assert.Equal("MM", message.Status.Units);
    }

    [Fact]
    public void Parse_Should_Preserve_Unknown_Parameters()
    {
        var message = _parser.Parse(
            "STATE:Ready TEMPERATURE:42");

        Assert.Equal(
            ControllerMessageKind.Status,
            message.Kind);

        Assert.True(
            message.Status!.TryGetValue(
                "TEMPERATURE",
                out string temperature));

        Assert.Equal("42", temperature);
    }

    [Fact]
    public void Parse_Should_Read_Grbl_Mpos_Status_Frame()
    {
        var message = _parser.Parse("<Idle|MPos:12.5,-3.25,0.0|FS:250,0>");
        Assert.Equal(ControllerMessageKind.Status, message.Kind);
        Assert.Equal("Idle", message.Status!.State);
        Assert.Equal(12.5, message.Status.X);
        Assert.Equal(-3.25, message.Status.Y);
        Assert.Equal(0.0, message.Status.Z);
        Assert.Equal(250.0, message.Status.Feed);
    }

    [Fact]
    public void Parse_Should_Prefer_Mpos_Over_Wpos()
    {
        var message = _parser.Parse("<Run|MPos:10,20,30|WPos:1,2,3>");
        Assert.Equal(10.0, message.Status!.X);
        Assert.Equal(20.0, message.Status.Y);
        Assert.Equal(30.0, message.Status.Z);
    }

    [Fact]
    public void Parse_Should_Read_M114_Colon_Coordinates()
    {
        var message = _parser.Parse("X:0.000 Y:0.000 Z:0.000");
        Assert.Equal(ControllerMessageKind.Status, message.Kind);
        Assert.Equal(0.0, message.Status!.X);
        Assert.Equal(0.0, message.Status.Y);
        Assert.Equal(0.0, message.Status.Z);
    }

    [Fact]
    public void Parse_Should_Classify_Unknown_Message()
    {
        var message = _parser.Parse("Some controller response");

        Assert.Equal(
            ControllerMessageKind.Unknown,
            message.Kind);
    }

    [Fact]
    public void TryParse_Should_Return_False_For_Empty_Input()
    {
        bool result = _parser.TryParse(
            " ",
            out ControllerMessage? message);

        Assert.False(result);
        Assert.Null(message);
    }

    [Fact]
    public void Parse_Should_Reject_Empty_Input()
    {
        Assert.Throws<ArgumentException>(
            () => _parser.Parse(""));
    }

    [Fact]
    public void Status_Should_Reject_NonFinite_Numeric_Value()
    {
        var message = _parser.Parse("STATE:Ready X:NaN");

        Assert.Null(message.Status!.X);
    }
}