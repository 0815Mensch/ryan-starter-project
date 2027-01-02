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
    [InlineData("Verdict: ✅ Clean", ReviewVerdict.Clean)]
    [InlineData("Verdict: Clean ✅", ReviewVerdict.Clean)]
    [InlineData("> **Final verdict:** Clean", ReviewVerdict.Clean)]
    [InlineData("Overall verdict - clean", ReviewVerdict.Clean)]
    [InlineData("The verdict is Clean.", ReviewVerdict.Clean)]
    [InlineData("Verdict: The change is clean", ReviewVerdict.Clean)]
    [InlineData("Verdict: `Clean`", ReviewVerdict.Clean)]
    [InlineData("Verdict: [Clean]", ReviewVerdict.Clean)]
    [InlineData("Verdict: Clean overall", ReviewVerdict.Clean)]
    [InlineData("Verdict: Clean with two Minor findings", ReviewVerdict.Clean)]
    [InlineData("Verdict: Clean, except for two Minor findings", ReviewVerdict.Clean)]
    [InlineData("| Verdict | Clean |", ReviewVerdict.Clean)]
    [InlineData("## Verdict\n\n**Clean** (2 Minor)\n\nSet aside: none", ReviewVerdict.Clean)]
    [InlineData("- none\n\nClean", ReviewVerdict.Clean)]
    [InlineData("Final verdict - not clean", ReviewVerdict.NotClean)]
    [InlineData("Verdict: ❌ Not clean", ReviewVerdict.NotClean)]
    [InlineData("Verdict: NOT-CLEAN", ReviewVerdict.NotClean)]
    [InlineData("Verdict: It is not clean.", ReviewVerdict.NotClean)]
    [InlineData("Verdict: Not yet clean", ReviewVerdict.NotClean)]
    [InlineData("## Verdict\n\nNot clean\n\nSet aside: none", ReviewVerdict.NotClean)]
    [InlineData("Not clean", ReviewVerdict.NotClean)]
    [InlineData("- Critical: the fee\n\n**Not clean.**", ReviewVerdict.NotClean)]
    [InlineData("Verdict: Clean unless the fee matters", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Clean, but only if the fee is mended", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Clean, as long as the fee is right", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Clean, except for the fee", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Clean, subject to finding 1", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Clean (after the fix)", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Clean (not clean)", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Clean / Not clean", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Not clean / Clean", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: ~~Clean~~ Not clean", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: [ ] Clean [x] Not clean", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: !clean", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Clean?", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: Clean: no", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: almost clean", ReviewVerdict.Unreadable)]
    [InlineData("Clean, readable code.", ReviewVerdict.Unreadable)]
    [InlineData("Clean code", ReviewVerdict.Unreadable)]
    [InlineData("Verdict: none", ReviewVerdict.Unreadable)]
    [InlineData("", ReviewVerdict.Unreadable)]
    public void Assert_the_last_verdict_line_is_the_verdict(string review, ReviewVerdict verdict) =>
        Assert.Equal(verdict, ReviewVerdicts.FindLast(review));

    [Theory]
    [InlineData("Verdict:", ' ', "x")]
    [InlineData("Verdict: Clean", '-', "x")]
    [InlineData("Verdict: Clean", ' ', "x")]
    [InlineData("Verdict: Not", '*', "x")]
    [InlineData("", '[', "Clean")]
    public async Task Assert_a_very_long_verdict_line_is_read_at_once(string start, char repeated, string end)
    {
        string line = start + new string(repeated, 1_000_000) + end;

        await Task.Run(() => ReviewVerdicts.FindLast(line), TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }
}
