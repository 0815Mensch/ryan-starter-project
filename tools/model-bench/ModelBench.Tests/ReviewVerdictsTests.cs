using ModelBench.Running;

namespace ModelBench.Tests;

public sealed class ReviewVerdictsTests
{
    [Theory]
    [InlineData("Findings:\n- none\n\nVerdict: Clean", ReviewVerdict.Clean)]
    [InlineData("- Critical: the fee\r\nVerdict: Not clean\r\n", ReviewVerdict.NotClean)]
    [InlineData("**Verdict:** Not clean.", ReviewVerdict.NotClean)]
    [InlineData("**Verdict**: Not clean", ReviewVerdict.NotClean)]
    [InlineData("Verdict: **Not** clean", ReviewVerdict.NotClean)]
    [InlineData("- Verdict: Not clean", ReviewVerdict.NotClean)]
    [InlineData("## Verdict: Not clean", ReviewVerdict.NotClean)]
    [InlineData("**Verdict: clean**\n\n", ReviewVerdict.Clean)]
    [InlineData("Verdict: Clean\nI hope this helps.", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Clean or not clean", ReviewVerdict.Unreadable)]
    [InlineData("Not clean", ReviewVerdict.Unreadable)]
    [InlineData("", ReviewVerdict.Unreadable)]
    public void Assert_only_the_last_line_is_the_verdict(string review, ReviewVerdict verdict) =>
        Assert.Equal(verdict, ReviewVerdicts.Read(review));
}
