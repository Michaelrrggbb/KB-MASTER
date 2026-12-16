using KB.Master.Protocol.Parsing;

namespace KB.Master.Tests.Protocol;

public sealed class LineBufferTests
{
    [Fact]
    public void Append_Should_Return_Complete_Line()
    {
        var buffer = new LineBuffer();

        var lines = buffer.Append("STATE:Ready\n");

        Assert.Single(lines);
        Assert.Equal("STATE:Ready", lines[0]);
    }

    [Fact]
    public void Append_Should_Combine_Fragmented_Line()
    {
        var buffer = new LineBuffer();

        var first = buffer.Append("STA");
        var second = buffer.Append("TE:Ready\n");

        Assert.Empty(first);
        Assert.Single(second);
        Assert.Equal("STATE:Ready", second[0]);
    }

    [Fact]
    public void Append_Should_Return_Multiple_Lines()
    {
        var buffer = new LineBuffer();

        var lines = buffer.Append(
            "ok\nSTATE:Ready\nerror:Invalid command\n");

        Assert.Equal(3, lines.Count);
        Assert.Equal("ok", lines[0]);
        Assert.Equal("STATE:Ready", lines[1]);
        Assert.Equal("error:Invalid command", lines[2]);
    }

    [Fact]
    public void Append_Should_Handle_Crlf()
    {
        var buffer = new LineBuffer();

        var lines = buffer.Append("ok\r\n");

        Assert.Single(lines);
        Assert.Equal("ok", lines[0]);
    }

    [Fact]
    public void Append_Should_Ignore_Empty_Lines()
    {
        var buffer = new LineBuffer();

        var lines = buffer.Append("\n\nok\n\n");

        Assert.Single(lines);
        Assert.Equal("ok", lines[0]);
    }

    [Fact]
    public void Append_Should_Discard_Overlong_Line()
    {
        var buffer = new LineBuffer(maximumLineLength: 5);

        var first = buffer.Append("123456789\n");
        var second = buffer.Append("ok\n");

        Assert.Empty(first);
        Assert.Single(second);
        Assert.Equal("ok", second[0]);
        Assert.Equal(1, buffer.DiscardedLineCount);
    }

    [Fact]
    public void Reset_Should_Clear_Partial_Line()
    {
        var buffer = new LineBuffer();

        buffer.Append("STATE:");

        buffer.Reset();

        var lines = buffer.Append("ok\n");

        Assert.Single(lines);
        Assert.Equal("ok", lines[0]);
    }

    [Fact]
    public void Append_Should_Reject_Null_Fragment()
    {
        var buffer = new LineBuffer();

        Assert.Throws<ArgumentNullException>(
            () => buffer.Append(null!));
    }
}