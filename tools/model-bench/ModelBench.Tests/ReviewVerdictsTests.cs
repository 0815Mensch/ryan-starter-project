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
    [InlineData("Verdict: Not clean — one Critical finding", ReviewVerdict.NotClean)]
    [InlineData("**Verdict: Not clean** (one Critical finding)", ReviewVerdict.NotClean)]
    [InlineData("Verdict: Not clean because of finding 1.", ReviewVerdict.NotClean)]
    [InlineData("Verdict: Clean (2 Minor)", ReviewVerdict.Clean)]
    [InlineData("Verdict: Clean - two Minor findings.", ReviewVerdict.Clean)]
    [InlineData("```\nVerdict: Not clean\n```", ReviewVerdict.NotClean)]
    [InlineData("Verdict: Clean\r\n~~~~\r\n\r\n", ReviewVerdict.Clean)]
    [InlineData("Verdict: Clean, or Not clean. Critical or Important means Not clean.", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Clean once the fee is mended", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Not cleanly split", ReviewVerdict.Unreadable)]
    [InlineData("```", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Clean\nI hope this helps.", ReviewVerdict.Clean)]
    [InlineData("Verdict: Not clean\n\nSet aside: none", ReviewVerdict.NotClean)]
    [InlineData("Verdict: Not clean\nMended.\nVerdict: Clean", ReviewVerdict.Clean)]
    [InlineData("Verdict: Clean or not clean", ReviewVerdict.Unreadable)]
    [InlineData("Not clean", ReviewVerdict.Unreadable)]
    [InlineData("", ReviewVerdict.Unreadable)]
    public void Assert_the_last_verdict_line_is_the_verdict(string review, ReviewVerdict verdict) =>
        Assert.Equal(verdict, ReviewVerdicts.FindLast(review));
}
