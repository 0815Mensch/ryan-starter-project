using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class JudgeTests
{
    [Theory]
    [InlineData("**A:** 4/5 - fine\n**B:** 4/5 - fine")]
    [InlineData("- Change A: **4** — fine\n- Change B: **4** — fine")]
    [InlineData("> A. 4: fine\n> B. 4. fine")]
    public async Task Assert_scores_in_another_form_are_stored(string answer)
    {
        _scoring.AddRun(Rough);
        _scoring.Sessions.Answer = _ => MockJudgeSessions.Reply(answer);

        await _scoring.JudgeAsync();

        Assert.NotEmpty(_scoring.ReadScores());
        Assert.All(_scoring.ReadScores(), score => Assert.Equal((4, "fine"), (score.Points, score.Reason)));
    }
}
