using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class ReplyLineTests
{
    [Theory]
    [InlineData("READY")]
    [InlineData("All mended.\n\nREADY\n")]
    [InlineData("**READY**")]
    [InlineData("`READY`.")]
    public void Assert_a_last_line_of_READY_is_ready(string finalText) =>
        Assert.Equal(new Ready(), ReplyLine.Read(finalText));

    [Theory]
    [InlineData("BLOCKED the fee of a lost tool", "the fee of a lost tool")]
    [InlineData("I stopped.\nBLOCKED: which fee?\n", "which fee?")]
    [InlineData("**BLOCKED** which fee?", "which fee?")]
    [InlineData("`BLOCKED which fee?`", "which fee?")]
    [InlineData("BLOCKED", "")]
    public void Assert_a_last_line_of_BLOCKED_is_blocked_with_its_text(string finalText, string what) =>
        Assert.Equal(new Blocked(what), ReplyLine.Read(finalText));

    [Theory]
    [InlineData("")]
    [InlineData("Done.")]
    [InlineData("READY\nThe shelf is mended.")]
    [InlineData("ALREADY")]
    [InlineData("READY for a review")]
    [InlineData("Not READY")]
    [InlineData("ready")]
    [InlineData("BLOCKEDNESS")]
    public void Assert_any_other_last_line_is_unreadable(string finalText) =>
        Assert.Equal(new Unreadable(), ReplyLine.Read(finalText));
}
