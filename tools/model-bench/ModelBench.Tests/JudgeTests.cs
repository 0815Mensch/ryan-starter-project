using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class JudgeTests : IDisposable
{
    private static readonly string Rough = MockScoring.CreateDiffWorth(2, "rough");

    private static readonly string Plain = MockScoring.CreateDiffWorth(3, "plain");

    private static readonly string Tidy = MockScoring.CreateDiffWorth(4, "tidy");

    private readonly MockScoring _scoring = new MockScoring();

    public enum Changed
    {
        Diff,
        Ticket,
        Reference,
        Rubric,
        JudgeModel,
        Effort,
        Frame,
    }

    public void Dispose() => _scoring.Dispose();

    [Fact]
    public async Task Assert_groups_have_at_most_4_and_always_the_reference()
    {
        foreach (int number in Enumerable.Range(1, 7))
        {
            _scoring.AddRun(MockScoring.CreateDiffWorth(3, $"change {number}"));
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
                change => !change.Text.Contains("worth", StringComparison.Ordinal)).Letter);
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
            MockScoring.CreateNewFileDiff(file: "specs/fee/spec.md", line: "a spec of the with-skills setup"),
            MockScoring.CreateFeeDiff("// the changed fee"),
            MockScoring.CreateNewFileDiff(file: "notes.md", line: "a note on the side"),
            MockScoring.CreateNewFileDiff(file: "tests/Toolshed.Tests/FeeTests.cs", line: "the added test")));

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
    public async Task Assert_a_judge_with_a_differing_list_stops_and_stores_no_score()
    {
        _scoring.AddRun(Rough);
        _scoring.Sessions.Answer = prompt =>
        {
            Finished reply = MockJudgeSessions.Reply(_scoring.Sessions.ScoreByMark(prompt));
            LaunchSurface withTools = MockLaunch.Expect(LaunchMode.WithoutSkills);
            return reply with { Output = MockLaunch.NameMissingLists(reply.Output, withTools) };
        };

        JudgeResult result = await _scoring.JudgeAsync();

        Assert.Contains("tools +Bash", Assert.IsType<JudgeStopped>(result).Reason, StringComparison.Ordinal);
        Assert.Empty(_scoring.ReadScores());
    }

    [Fact]
    public async Task Assert_a_score_keeps_the_lists_of_its_judge()
    {
        _scoring.AddRun(Rough);

        await _scoring.JudgeAsync();

        Assert.All(_scoring.ReadScores(), score =>
            Assert.Equal(MockLaunch.Expect(LaunchMode.Judging).Agents.Count, score.LaunchSurface?.Agents.Count));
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
    [InlineData(Changed.Effort)]
    [InlineData(Changed.Frame)]
    public async Task Assert_a_change_of_diff_ticket_reference_rubric_model_effort_or_frame_scores_again(
        Changed changed)
    {
        _scoring.AddRun(Rough);
        await _scoring.JudgeAsync();

        ChangeScoringInput(changed);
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
        _scoring.Sessions.Answer = _ => MockJudgeSessions.Reply(answer);

        JudgeResult result = await _scoring.JudgeAsync();

        Assert.Equal(new Judged(Scored: 0, UnreadableGroups: 1), result);
        Assert.Empty(_scoring.ReadScores());
    }

    [Fact]
    public async Task Assert_a_usage_limit_without_a_reset_time_names_no_time()
    {
        _scoring.AddRun(Rough);
        _scoring.Sessions.Answer = _ => MockSessions.FinishWithTooManyRequests("""{"status":"rejected"}""");

        JudgeResult result = await _scoring.JudgeAsync();

        JudgeStopped stopped = Assert.IsType<JudgeStopped>(result);
        Assert.Equal("Usage limit. Give the same command again later.", stopped.Reason);
    }

    [Fact]
    public async Task Assert_a_usage_limit_in_scoring_stops_the_matching_of_findings_too()
    {
        _scoring.AddRun(Rough);
        _scoring.SavePlantedReview(findings: "- Important: src/Toolshed/Fee.cs:3: the fee is a cent high");
        _scoring.WriteBenchFile(FindingMatches.PromptFile, "Say yes or no.");
        _scoring.Sessions.Answer = _ => MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp);

        ExitCode ended = await _scoring.RunCommandAsync("--judge");

        Assert.Equal(ExitCode.Stopped, ended);
        Assert.Single(_scoring.Sessions.Requests);
        Assert.Empty(new MatchStore(_scoring.ResultsFolder).ReadAll());
    }

    [Fact]
    public async Task Assert_an_unreadable_scoring_answer_still_matches_the_findings_and_stops()
    {
        _scoring.AddRun(Rough);
        _scoring.SavePlantedReview(findings: "- Important: src/Toolshed/Fee.cs:3: the fee is a cent high");
        _scoring.WriteBenchFile(FindingMatches.PromptFile, "Say yes or no.");
        _scoring.Sessions.Answer = _ =>
            MockJudgeSessions.Reply(_scoring.Sessions.Requests.Count == 1 ? "A: 4" : "1: yes");

        ExitCode ended = await _scoring.RunCommandAsync("--judge");

        Assert.Equal(ExitCode.Stopped, ended);
        Assert.Equal(2, _scoring.Sessions.Requests.Count);
        Assert.Single(new MatchStore(_scoring.ResultsFolder).ReadAll());
    }

    [Fact]
    public async Task Assert_a_stopped_judge_session_keeps_what_is_scored_and_stops()
    {
        foreach (int number in Enumerable.Range(1, 4))
        {
            _scoring.AddRun(MockScoring.CreateDiffWorth(3, $"change {number}"));
        }

        _scoring.StopAfterSessions(1);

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
    public async Task Assert_an_unreadable_answer_ends_the_command_as_stopped()
    {
        _scoring.AddRun(Rough);
        _scoring.Sessions.Answer = _ => MockJudgeSessions.Reply("No idea.");

        ExitCode judged = await _scoring.RunCommandAsync("--judge");

        Assert.Equal(ExitCode.Stopped, judged);
    }

    [Fact]
    public async Task Assert_the_stored_frame_hash_follows_the_sent_prompt()
    {
        string reference = await File.ReadAllTextAsync(
            _scoring.Ticket.ReferenceDiff,
            TestContext.Current.CancellationToken);
        _scoring.AddRun(reference);

        await _scoring.JudgeAsync();

        string frame = Assert.Single(_scoring.Sessions.Requests).Prompt
            .Replace(MockScoring.Rubric, PromptFrame.Rubric, StringComparison.Ordinal)
            .Replace(_scoring.Ticket.Text.TrimEnd(), PromptFrame.Ticket, StringComparison.Ordinal)
            .Replace(_scoring.Ticket.SpecText.TrimEnd(), PromptFrame.Spec, StringComparison.Ordinal)
            .Replace(CodeChange.Of(reference).Text.TrimEnd(), PromptFrame.Scored, StringComparison.Ordinal)
            .Replace(
                ShowFeeFile($"// {MockScoring.ReferenceLine}"),
                ShowFile(PromptFrame.Path, PromptFrame.Scored),
                StringComparison.Ordinal);
        Assert.Equal(CodeChange.HashText(frame), Assert.Single(_scoring.ReadScores()).FrameHash);
    }

    private void ChangeScoringInput(Changed changed)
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
                _scoring.WriteBenchFile(file: "judge.md", text: "A stricter rubric.");
                break;
            case Changed.Effort:
                _scoring.RewriteScores(score => score with { JudgeEffort = "low" });
                break;
            case Changed.Frame:
                _scoring.RewriteScores(score => score with { FrameHash = "older frame" });
                break;
            default:
                _scoring.JudgeModel = "claude-fable-6";
                break;
        }
    }
}
