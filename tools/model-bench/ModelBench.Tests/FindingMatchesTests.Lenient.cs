using ModelBench.Judging;

namespace ModelBench.Tests;

public sealed partial class FindingMatchesTests
{
    [Theory]
    [InlineData("**1:** Yes - It names the cent.")]
    [InlineData("- 1. yes — It names the cent.")]
    [InlineData("Finding 1: **yes**: It names the cent.")]
    [InlineData("`1`) YES. It names the cent.")]
    public async Task Assert_a_judges_answer_in_another_form_is_stored(string answer)
    {
        Save(caseName: Planted, findings: Named);
        _explain = _ => answer;

        await MatchAsync();

        FindingMatch match = Assert.Single(Matches);
        Assert.True(match.IsMatch);
        Assert.Equal("It names the cent.", match.Reason);
    }

    [Theory]
    [InlineData("1: yes or no - It names the cent.")]
    [InlineData("1: yes/no - It names the cent.")]
    [InlineData("1: Yes - It names the cent.\n**1.** No - It does not.")]
    [InlineData("1: Yes")]
    [InlineData("Yes - It names the cent.")]
    public async Task Assert_a_judges_answer_that_is_unclear_or_doubled_stores_nothing(string answer)
    {
        Save(caseName: Planted, findings: Named);
        _explain = _ => answer;

        MatchResult result = await MatchAsync();

        Assert.Equal(1, Assert.IsType<Matched>(result).UnreadableReviews);
        Assert.Empty(Matches);
    }
}
