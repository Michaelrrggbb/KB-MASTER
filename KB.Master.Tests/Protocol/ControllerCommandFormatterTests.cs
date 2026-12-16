using KB.Master.Protocol.Commands;

namespace KB.Master.Tests.Protocol;

public sealed class ControllerCommandFormatterTests
{
    private readonly ControllerCommandFormatter _formatter = new();

    [Theory]
    [InlineData("G0 X10", "G0 X10")]
    [InlineData("  G1 X20 Y30  ", "G1 X20 Y30")]
    [InlineData("M30", "M30")]
    public void FormatGCode_Should_Return_Valid_Command(
        string input,
        string expected)
    {
        string result = _formatter.FormatGCode(input);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void FormatGCode_Should_Reject_Empty_Command()
    {
        Assert.Throws<ArgumentException>(
            () => _formatter.FormatGCode(""));
    }

    [Fact]
    public void FormatGCode_Should_Reject_Newline()
    {
        Assert.Throws<ArgumentException>(
            () => _formatter.FormatGCode("G0 X10\nG0 X20"));
    }

    [Fact]
    public void FormatGCode_Should_Reject_NonAscii_Characters()
    {
        Assert.Throws<ArgumentException>(
            () => _formatter.FormatGCode("G0 X10 ; тест"));
    }

    [Fact]
    public void FormatGCode_Should_Reject_Overlong_Command()
    {
        string command = new('X', 257);

        Assert.Throws<ArgumentException>(
            () => _formatter.FormatGCode(command));
    }

    [Theory]
    [InlineData(RealtimeCommand.Pause, '!')]
    [InlineData(RealtimeCommand.Resume, '~')]
    [InlineData(RealtimeCommand.QueryStatus, '?')]
    public void FormatRealtime_Should_Return_Correct_Symbol(
        RealtimeCommand command,
        char expected)
    {
        char result = _formatter.FormatRealtime(command);

        Assert.Equal(expected, result);
    }
}