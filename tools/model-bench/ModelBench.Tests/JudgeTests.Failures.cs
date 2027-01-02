using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class JudgeTests
{
    [Fact]
    public async Task Assert_a_change_that_makes_its_judge_sessions_fail_stops_no_other_ticket()
    {
        _scoring.AddRun(Rough);
        Ticket other = _scoring.AddTicket("9-9-other");
        _scoring.Add(Tidy, run => run with { Ticket = other.Name });
        _scoring.Sessions.Answer = prompt => prompt.Contains("rough", StringComparison.Ordinal)
            ? MockJudgeSessions.Fail()
            : MockJudgeSessions.Reply(_scoring.Sessions.ScoreByMark(prompt));

        JudgeResult result = await _scoring.JudgeAsync();

        Assert.Equal(new Judged(Scored: 6, UnreadableGroups: 3), result);
        Assert.Empty(_scoring.ReadPoints(Rough));
        Assert.Contains("The judge crashed", _scoring.Output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_judge_that_answers_nothing_any_more_stops_the_judging()
    {
        _scoring.AddRun(Rough);
        _scoring.Sessions.Answer = _ => MockJudgeSessions.Fail();

        JudgeStopped stopped = Assert.IsType<JudgeStopped>(await _scoring.JudgeAsync());

        Assert.Contains("The judge crashed", stopped.Reason, StringComparison.Ordinal);
        Assert.Equal(2, _scoring.Sessions.Requests.Count);
    }

    [Fact]
    public async Task Assert_a_full_drive_stops_the_judging_without_a_trial_question()
    {
        _scoring.AddRun(Rough);
        _scoring.Sessions.Answer = _ => new FilledDisk(Output: "", Errors: "");

        Assert.IsType<JudgeStopped>(await _scoring.JudgeAsync());

        Assert.Single(_scoring.Sessions.Requests);
    }
}
