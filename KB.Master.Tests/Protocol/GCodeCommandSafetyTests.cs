using KB.Master.Protocol.Commands;

namespace KB.Master.Tests.Protocol;

public sealed class GCodeCommandSafetyTests
{
    [Theory]
    [InlineData("G0 X10")]
    [InlineData("G1 X10 F100")]
    [InlineData("G2 X10 Y10 I5 J0")]
    [InlineData("G3 X10 Y10 I5 J0")]
    [InlineData("N120 G1 X10")]
    [InlineData("G28")]
    [InlineData("G38.2 Z-5 F50")]
    [InlineData("G81 X10 Y10 Z-2")]
    public void MotionCommands_AreClassifiedAsPotentialMovement(string command)
    {
        Assert.True(GCodeCommandSafety.MayMoveMachine(command));
    }

    [Theory]
    [InlineData("G20")]
    [InlineData("G21")]
    [InlineData("G90")]
    [InlineData("G91")]
    [InlineData("M114")]
    [InlineData("M5")]
    [InlineData("?")]
    [InlineData("")]
    [InlineData("   ")]
    public void NonMotionOrDiagnosticCommands_DoNotTriggerMotionWarning(string command)
    {
        Assert.False(GCodeCommandSafety.MayMoveMachine(command));
    }
}
