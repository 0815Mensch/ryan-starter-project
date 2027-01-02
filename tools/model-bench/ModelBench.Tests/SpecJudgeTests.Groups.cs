using ModelBench.Judging;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class SpecJudgeTests
{
    [Fact]
    public async Task Assert_a_failed_session_in_the_spec_scores_stops_no_other_group()
    {
        _scoring.AddSpecRun(MockScoring.CreateSpecWorth(3, "plain"));
        _scoring.Sessions.Answer = prompt => _scoring.Sessions.Requests.Count == 1
            ? MockJudgeSessions.Fail()
            : MockJudgeSessions.Reply(_scoring.Sessions.ScoreByMark(prompt));

        JudgeResult result = await _scoring.JudgeSpecsAsync();

        Assert.Equal(new Judged(Scored: 4, UnreadableGroups: 1), result);
    }

    [Fact]
    public async Task Assert_every_group_holds_the_approved_spec_under_a_letter()
    {
        foreach (int number in Enumerable.Range(1, 7))
        {
            _scoring.AddSpecRun(MockScoring.CreateSpecWorth(3, $"number {number}"));
        }

        JudgeResult result = await _scoring.JudgeSpecsAsync();

        string[] prompts = [.. _scoring.Sessions.Requests.Select(call => call.Prompt)];
        Assert.Equal(
            [4, 4, 2, 4, 4, 2, 4, 4, 2],
            prompts.Select(prompt => MockJudgeSessions.ReadLetters(prompt).Count));
        Assert.All(prompts, prompt => Assert.Single(
            MockJudgeSessions.ReadLetters(prompt),
            spec => spec.Text.Contains(MockRepository.SpecText, StringComparison.Ordinal)));
        Assert.Equal(new Judged(Scored: 30, UnreadableGroups: 0), result);
        Assert.Equal(30, _scoring.ReadSpecScores().Count);
    }

    [Fact]
    public async Task Assert_a_spec_too_long_for_the_judge_stops_no_other_spec()
    {
        string largest = MockScoring.CreateSpecWorth(4, new string('a', 300_000));
        _scoring.AddSpecRun(largest);
        _scoring.AddSpecRun(Rough);
        _scoring.Sessions.Answer = prompt => prompt.Length > 300_000
            ? MockJudgeSessions.RefuseAsTooLong()
            : MockJudgeSessions.Reply(_scoring.Sessions.ScoreByMark(prompt));

        JudgeResult result = await _scoring.JudgeSpecsAsync();

        Assert.Equal(new Judged(Scored: 6, UnreadableGroups: 3), result);
        Assert.Equal([2, 2, 2], _scoring.ReadSpecPoints(Rough));
        Assert.Empty(_scoring.ReadSpecPoints(largest));
    }

    [Fact]
    public async Task Assert_a_spec_no_model_can_read_is_put_into_no_group()
    {
        _scoring.AddSpecRun(MockScoring.CreateSpecWorth(4, new string('a', 5_000_000)));
        _scoring.AddSpecRun(Rough);

        JudgeResult result = await _scoring.JudgeSpecsAsync();

        Assert.Equal(new Judged(Scored: 6, UnreadableGroups: 1), result);
        Assert.Equal(3, _scoring.Sessions.Requests.Count);
    }

    [Fact]
    public async Task Assert_a_stopped_call_goes_on_without_scoring_a_spec_again()
    {
        _scoring.AddSpecRun(Rough);
        _scoring.StopAfterSessions(1);
        await _scoring.JudgeSpecsAsync();
        _scoring.Sessions.Answer = prompt => MockJudgeSessions.Reply(_scoring.Sessions.ScoreByMark(prompt));
        int before = _scoring.Sessions.Requests.Count;

        JudgeResult result = await _scoring.JudgeSpecsAsync();

        Assert.Equal(before + 2, _scoring.Sessions.Requests.Count);
        Assert.Equal(new Judged(Scored: 4, UnreadableGroups: 0), result);
        Assert.Equal([2, 2, 2], _scoring.ReadSpecPoints(Rough));
    }

    [Fact]
    public async Task Assert_a_single_score_of_a_spec_stored_before_counts_as_one_of_the_3()
    {
        _scoring.AddSpecRun(Rough);
        await _scoring.JudgeSpecsAsync();
        _scoring.KeepOneScoreEach();

        JudgeResult result = await _scoring.JudgeSpecsAsync();

        Assert.Equal(5, _scoring.Sessions.Requests.Count);
        Assert.Equal(new Judged(Scored: 4, UnreadableGroups: 0), result);
        Assert.Equal([2, 2, 2], _scoring.ReadSpecPoints(Rough));
    }
}
