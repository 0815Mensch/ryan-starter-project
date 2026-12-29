using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class JudgeTests : IDisposable
{
    private static readonly string Rough = MockScoring.ChangeWorth(2, "rough");

    private static readonly string Plain = MockScoring.ChangeWorth(3, "plain");

    private static readonly string Tidy = MockScoring.ChangeWorth(4, "tidy");

    private readonly MockScoring _scoring = new MockScoring();

    public enum Changed
    {
        Diff,
        Ticket,
        Reference,
        Rubric,
        JudgeModel,
    }

    public void Dispose() => _scoring.Dispose();

    [Fact]
    public async Task Assert_groups_have_at_most_4_and_always_the_reference()
    {
        foreach (int number in Enumerable.Range(1, 7))
        {
            _scoring.AddRun(MockScoring.ChangeWorth(3, $"change {number}"));
        }

        await _scoring.JudgeAsync();

        int[] sizes = [.. _scoring.Sessions.Requests.Select(call => MockJudgeSessions.ReadLetters(call.Prompt).Count)];
        Assert.Equal([4, 4, 2], sizes);
        Assert.All(_scoring.Sessions.Requests, call => Assert.Contains(
            MockScoring.ReferenceLine,
            call.Prompt,
            StringComparison.Ordinal));
        Assert.Equal(8, _scoring.ReadScores().Count);
    }

    [Fact]
    public async Task Assert_letters_are_random_and_mapped_back()
    {
        HashSet<string> referenceLetters = [];
        foreach (int seed in Enumerable.Range(1, 8))
        {
            using MockScoring scoring = new MockScoring();
            scoring.AddRun(Rough);
            scoring.AddRun(Plain);
            scoring.AddRun(Tidy);

            await scoring.JudgeAsync(seed);

            string prompt = Assert.Single(scoring.Sessions.Requests).Prompt;
            referenceLetters.Add(Assert.Single(
                MockJudgeSessions.ReadLetters(prompt),
                change => !change.Diff.Contains("worth", StringComparison.Ordinal)).Letter);
            Assert.Equal(
                [2, 3, 4],
                [scoring.ReadPoints(Rough), scoring.ReadPoints(Plain), scoring.ReadPoints(Tidy)]);
        }

        Assert.True(referenceLetters.Count > 1);
    }

    [Fact]
    public async Task Assert_only_passing_diffs_are_scored()
    {
        _scoring.AddRun(Rough);
        _scoring.Add(Plain, run => run with { IsPassed = false, Reason = FailReason.CheckFailed });
        _scoring.Add(Tidy, run => run with { Key = run.Key with { Ticket = "older ticket" } });

        await _scoring.JudgeAsync();

        string prompt = Assert.Single(_scoring.Sessions.Requests).Prompt;
        Assert.Equal(2, MockJudgeSessions.ReadLetters(prompt).Count);
        Assert.Contains("rough", prompt, StringComparison.Ordinal);
        Assert.Equal(2, _scoring.ReadScores().Count);
    }

    [Fact]
    public async Task Assert_the_judge_sees_only_src_and_tests()
    {
        _scoring.AddRun(string.Concat(
            MockScoring.ChangeFile("specs/fee/spec.md", "a spec of the with-skills setup"),
            MockScoring.ChangeFile("src/Toolshed/Fee.cs", "the changed fee"),
            MockScoring.ChangeFile("notes.md", "a note on the side"),
            MockScoring.ChangeFile("tests/Toolshed.Tests/FeeTests.cs", "the added test")));

        await _scoring.JudgeAsync();

        string prompt = Assert.Single(_scoring.Sessions.Requests).Prompt;
        Assert.Contains(MockScoring.Rubric, prompt, StringComparison.Ordinal);
        Assert.Contains(MockRepository.TicketTitle, prompt, StringComparison.Ordinal);
        Assert.Contains("the changed fee", prompt, StringComparison.Ordinal);
        Assert.Contains("the added test", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("with-skills setup", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("a note on the side", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("haiku", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_judge_is_fable_at_high_effort()
    {
        _scoring.AddRun(Rough);

        await _scoring.JudgeAsync();

        Assert.Equal("fable@high", $"{Assert.Single(_scoring.Sessions.Requests).Model}");
        Score score = _scoring.ReadScores()[0];
        Assert.Equal(MockJudgeSessions.ModelId, score.JudgeModel);
        Assert.Equal(MockJudgeSessions.SessionId, score.JudgeSession);
    }

    [Fact]
    public async Task Assert_a_scored_diff_is_not_scored_again()
    {
        _scoring.AddRun(Rough);
        await _scoring.JudgeAsync();
        _scoring.AddRun(Rough);

        JudgeResult result = await _scoring.JudgeAsync();

        Assert.Single(_scoring.Sessions.Requests);
        Assert.Equal(new Judged(Scored: 0, UnreadableGroups: 0), result);
    }

    [Fact]
    public async Task Assert_a_later_group_keeps_the_references_first_score()
    {
        _scoring.AddRun(Rough);
        await _scoring.JudgeAsync();
        _scoring.AddRun(Plain);
        _scoring.Sessions.ReferencePoints = 1;

        await _scoring.JudgeAsync();

        Assert.Equal(3, _scoring.ReadPoints(Plain));
        Assert.Equal(3, _scoring.ReadScores().Count);
        Assert.DoesNotContain(_scoring.ReadScores(), score => score.Points == 1);
    }

    [Fact]
    public async Task Assert_a_change_equal_to_the_reference_has_its_score()
    {
        string reference = await File.ReadAllTextAsync(
            _scoring.Ticket.ReferenceDiff,
            TestContext.Current.CancellationToken);
        _scoring.AddRun(reference);

        await _scoring.JudgeAsync();

        string prompt = Assert.Single(_scoring.Sessions.Requests).Prompt;
        Assert.Single(MockJudgeSessions.ReadLetters(prompt));
        Assert.Equal(5, _scoring.ReadPoints(reference));
    }

    [Theory]
    [InlineData(Changed.Diff)]
    [InlineData(Changed.Ticket)]
    [InlineData(Changed.Reference)]
    [InlineData(Changed.Rubric)]
    [InlineData(Changed.JudgeModel)]
    public async Task Assert_a_change_of_diff_ticket_reference_rubric_or_model_scores_again(Changed changed)
    {
        _scoring.AddRun(Rough);
        await _scoring.JudgeAsync();

        Change(changed);
        await _scoring.JudgeAsync();

        Assert.Equal(2, _scoring.Sessions.Requests.Count);
    }

    [Theory]
    [InlineData("A: 4")]
    [InlineData("A: 4\nB: 4\nB: 2")]
    [InlineData("A: 4\nB: 6")]
    [InlineData("A: 4\nC: 4")]
    public async Task Assert_an_answer_with_a_missing_letter_stores_nothing_for_the_group(string answer)
    {
        _scoring.AddRun(Rough);
        _scoring.Sessions.Answer = _ => MockReviewedRun.Finish("judge", MockJudgeSessions.ModelId, answer);

        JudgeResult result = await _scoring.JudgeAsync();

        Assert.Equal(new Judged(Scored: 0, UnreadableGroups: 1), result);
        Assert.Empty(_scoring.ReadScores());
    }

    [Fact]
    public async Task Assert_a_stopped_judge_session_keeps_what_is_scored_and_stops()
    {
        foreach (int number in Enumerable.Range(1, 4))
        {
            _scoring.AddRun(MockScoring.ChangeWorth(3, $"change {number}"));
        }

        _scoring.Sessions.Answer = prompt => _scoring.Sessions.Requests.Count == 1
            ? MockReviewedRun.Finish("judge", MockJudgeSessions.ModelId, _scoring.Sessions.ScoreByMark(prompt))
            : MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp);

        JudgeResult result = await _scoring.JudgeAsync();

        JudgeStopped stopped = Assert.IsType<JudgeStopped>(result);
        Assert.Contains("Usage limit", stopped.Reason, StringComparison.Ordinal);
        Assert.Equal(4, stopped.Scored);
        Assert.Equal(4, _scoring.ReadScores().Count);
    }

    [Fact]
    public async Task Assert_a_ticket_without_a_reference_is_not_scored_and_said()
    {
        _scoring.AddRun(Rough);
        File.Delete(_scoring.Ticket.ReferenceDiff);

        await _scoring.JudgeAsync();

        Assert.Empty(_scoring.Sessions.Requests);
        Assert.Contains("no reference", _scoring.Output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_report_shows_the_mean_beside_the_references_score()
    {
        _scoring.Sessions.ReferencePoints = 4;
        _scoring.AddRun(Rough);
        _scoring.AddRun(Plain);
        ExitCode judged = await _scoring.RunCommandAsync("--judge");
        _scoring.AddRun(Tidy);

        await _scoring.RunCommandAsync("--report");

        Assert.Equal(ExitCode.Done, judged);
        string report = _scoring.Output.ToString();
        Assert.Contains("| 2.50 (2 of 3 scored) | 4.00 | claude-fable-5-2 |", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_report_shows_no_score_of_an_older_rubric()
    {
        _scoring.AddRun(Rough);
        await _scoring.RunCommandAsync("--judge");
        _scoring.WriteBenchFile("judge.md", "A stricter rubric.");

        await _scoring.RunCommandAsync("--report");

        Assert.Contains("| none | none | none |", _scoring.Output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_an_unreadable_answer_ends_the_command_as_stopped()
    {
        _scoring.AddRun(Rough);
        _scoring.Sessions.Answer = _ => MockReviewedRun.Finish("judge", MockJudgeSessions.ModelId, "No idea.");

        ExitCode judged = await _scoring.RunCommandAsync("--judge");

        Assert.Equal(ExitCode.Stopped, judged);
    }

    [Fact]
    public void Assert_windows_line_ends_do_not_change_a_change()
    {
        CodeChange windows = CodeChange.Of(Rough.ReplaceLineEndings("\r\n"));

        Assert.Equal(CodeChange.Of(Rough), windows);
    }

    private void Change(Changed changed)
    {
        switch (changed)
        {
            case Changed.Diff:
                _scoring.AddRun(Plain);
                break;
            case Changed.Ticket:
                File.AppendAllText(Path.Combine(_scoring.Ticket.Folder, "ticket.md"), "One more rule.\n");
                _scoring.AddRun(Rough);
                break;
            case Changed.Reference:
                File.WriteAllText(_scoring.Ticket.ReferenceDiff, Tidy);
                break;
            case Changed.Rubric:
                _scoring.WriteBenchFile("judge.md", "A stricter rubric.");
                break;
            default:
                _scoring.JudgeModel = "claude-fable-6";
                break;
        }
    }
}
