using KB.Master.Protocol.Commands;
using Xunit;

namespace KB.Master.Tests.Protocol;

public sealed class GCodeCommandSafetyTests
{
    [Theory]
    [InlineData("G0 X10", true)]
    [InlineData("G1 X10 Y20", true)]
    [InlineData("G2 X10 Y10 I5 J0", true)]
    [InlineData("G3 X10 Y10 I5 J0", true)]
    [InlineData("G28", true)]
    [InlineData("G38.2 Z-5", true)]
    [InlineData("G81 X10 Z-2", true)]
    [InlineData("N100 G1 X10", true)]
    [InlineData("G21 G1 X10", true)]
    [InlineData("G90 X10", true)]
    [InlineData("X10", true)]
    [InlineData("G999", true)]
    [InlineData("G10 L2 P1 X0", true)]
    [InlineData("G0", true)]
    public void MayMoveMachine_ReturnsTrue_ForPotentialMotion(string command, bool expected)
    {
        Assert.Equal(expected, GCodeCommandSafety.MayMoveMachine(command));
    }

    [Theory]
    [InlineData("G20")]
    [InlineData("G21")]
    [InlineData("G90")]
    [InlineData("G91")]
    [InlineData("G17")]
    [InlineData("G54")]
    [InlineData("M114")]
    [InlineData("M5")]
    [InlineData("?")]
    [InlineData("%")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("(G1 X10)")]
    [InlineData("M5 ; G1 X10")]
    [InlineData("G21 (G1 X10)")]
    public void MayMoveMachine_ReturnsFalse_ForKnownNonMotionOrEmptyCommands(string command)
    {
        Assert.False(GCodeCommandSafety.MayMoveMachine(command));
    }

    [Fact]
    public void MayMoveMachine_DetectsMotionAfterMultipleGWords()
    {
        Assert.True(GCodeCommandSafety.MayMoveMachine("G21 G90 G1 X25"));
    }

    [Fact]
    public void MayMoveMachine_DetectsModalAxisWordsWithoutExplicitMotionCode()
    {
        Assert.True(GCodeCommandSafety.MayMoveMachine("X25 Y10"));
    }

    [Fact]
    public void MayMoveMachine_IgnoresNestedParenthesisComments()
    {
        Assert.False(GCodeCommandSafety.MayMoveMachine("G21 (setup (G1 X10)) G90"));
    }
}
