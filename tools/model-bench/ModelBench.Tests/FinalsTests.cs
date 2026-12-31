using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class FinalsTests : IDisposable
{
    private static readonly Wrapper[] Wrappers = [Wrapper.ClaudeCode, Wrapper.OpenCode];

    private static readonly ModelChoice[] OneModel = [ModelChoice.Parse("gpt-oss:20b")];

    private readonly MockFinals _finals = new MockFinals(OneModel);

    public void Dispose() => _finals.Dispose();

    [Fact]
    public async Task Assert_the_finals_make_no_run_while_a_screen_result_is_missing_or_outdated()
    {
        await _finals.RunFirstStageAsync(Wrappers);
        FinalsRefused missing = Assert.IsType<FinalsRefused>(await _finals.RunAsync(Wrappers));
        await _finals.RunSecondStageAsync(Wrappers);
        _finals.Change(
            run => run.Is(Wrapper.OpenCode, ReviewMethod.WithoutSkills) && run.Ticket == ScreenTickets.Names[0],
            run => run with { Key = run.Key with { Shared = "old" } });
        int screened = _finals.Sessions;

        FinalsRefused outdated = Assert.IsType<FinalsRefused>(await _finals.RunAsync(Wrappers));

        Assert.Contains("gpt-oss=20b@nothink+skills on 2-1-opening-hours", missing.Why, StringComparison.Ordinal);
        Assert.DoesNotContain("gpt-oss=20b@nothink on 2-1-opening-hours", missing.Why, StringComparison.Ordinal);
        Assert.Contains("gpt-oss=20b@nothink~opencode on 2-1-opening-hours", outdated.Why, StringComparison.Ordinal);
        Assert.Equal(screened, _finals.Sessions);
    }

    [Fact]
    public async Task Assert_a_later_run_does_not_stand_in_for_a_missing_screen_run()
    {
        await _finals.ScreenAsync(Wrappers);
        await _finals.RunAsync(Wrappers, Wrapper.OpenCode);
        _finals.DeleteRun(Wrapper.ClaudeCode, ReviewMethod.WithoutSkills, repeat: 1);
        int before = _finals.Sessions;

        Assert.IsType<FinalsRefused>(await _finals.RunAsync(Wrappers, Wrapper.OpenCode));

        Assert.Equal(before, _finals.Sessions);
    }

    [Fact]
    public async Task Assert_the_finals_refuse_fewer_than_two_wrappers()
    {
        await _finals.ScreenAsync([Wrapper.ClaudeCode]);
        int screened = _finals.Sessions;

        FinalsRefused refused = Assert.IsType<FinalsRefused>(await _finals.RunAsync([Wrapper.ClaudeCode]));

        Assert.Contains("two wrappers", refused.Why, StringComparison.Ordinal);
        Assert.Equal(screened, _finals.Sessions);
    }

    [Fact]
    public async Task Assert_the_finals_name_the_finalists_and_wait_while_subagents_are_due()
    {
        await _finals.ScreenAsync(Wrappers);
        int screened = _finals.Sessions;

        FinalsAwaitSubagents waits = Assert.IsType<FinalsAwaitSubagents>(await _finals.RunAsync(Wrappers));

        Assert.Equal([Wrapper.OpenCode, Wrapper.ClaudeCode], waits.Finalists);
        Assert.Equal([Wrapper.OpenCode], waits.Due);
        Assert.Equal(screened, _finals.Sessions);
    }

    [Fact]
    public async Task Assert_the_finals_refuse_when_no_screen_run_counted()
    {
        await _finals.ScreenAsync(Wrappers);
        _finals.Change(_ => true, run => run with { IsPassed = false });
        int screened = _finals.Sessions;

        FinalsRefused refused = Assert.IsType<FinalsRefused>(await _finals.RunAsync(Wrappers, Wrapper.OpenCode));

        Assert.Contains("No finalist", refused.Why, StringComparison.Ordinal);
        Assert.Equal(screened, _finals.Sessions);
    }

    [Fact]
    public async Task Assert_the_screen_order_stays_as_it_was_whatever_the_later_runs_give()
    {
        await _finals.ScreenAsync(Wrappers);
        FinalsDone first = Assert.IsType<FinalsDone>(await _finals.RunAsync(Wrappers, Wrapper.OpenCode));
        _finals.Change(
            run => run.Is(Wrapper.OpenCode, ReviewMethod.WithoutSkills) && run.Repeat > 1,
            run => run with { IsPassed = false });

        FinalsDone again = Assert.IsType<FinalsDone>(await _finals.RunAsync(Wrappers, Wrapper.OpenCode));

        Assert.Equal(ReadScreenOrder(first), ReadScreenOrder(again));
    }

    [Fact]
    public async Task Assert_the_finals_compare_handoff_and_continuous_by_the_stored_scores()
    {
        await _finals.ScreenAsync(Wrappers);
        await _finals.RunAsync(Wrappers, Wrapper.OpenCode);
        _finals.WriteChange(
            Wrapper.ClaudeCode,
            ReviewMethod.Handoff,
            MockScoring.CreateDiffWorth(points: 3, name: "handoff"));
        _finals.WriteChange(
            Wrapper.ClaudeCode,
            ReviewMethod.Continuous,
            MockScoring.CreateDiffWorth(points: 5, name: "continuous"));
        await _finals.JudgeAsync();

        FinalsDone done = Assert.IsType<FinalsDone>(await _finals.RunAsync(Wrappers, Wrapper.OpenCode));

        Assert.Contains("handoff is not as good as continuous.", done.Markdown, StringComparison.Ordinal);
        Assert.Contains("passed, mean blind score 3.00; continuous:", done.Markdown, StringComparison.Ordinal);
        Assert.Contains("passed, mean blind score 5.00.", done.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_finals_command_names_the_finalists_and_those_due_for_subagents()
    {
        await _finals.ScreenAsync(Wrappers);

        ExitCode code = await _finals.RunCommandAsync(Wrappers);

        Assert.Equal(ExitCode.Stopped, code);
        Assert.Contains(
            "Finalists: opencode, claude. No run is made: build subagents, or record that there are none, for "
                + "opencode, then run --finals again.",
            _finals.Output,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_finals_command_is_done_only_when_no_run_is_missing()
    {
        await _finals.ScreenAsync(Wrappers);
        _finals.Change(
            run => Setup.FromFolderName(run.Setup).LocalWrapper == Wrapper.OpenCode,
            run => run with { IsPassed = false });

        ExitCode whole = await _finals.RunCommandAsync(Wrappers);
        _finals.DeleteRun(Wrapper.ClaudeCode, ReviewMethod.Handoff, repeat: 2);
        _finals.BreakSessions();
        int written = _finals.Output.Length;
        ExitCode lacking = await _finals.RunCommandAsync(Wrappers);

        Assert.Equal(ExitCode.Done, whole);
        Assert.Equal(ExitCode.Stopped, lacking);
        Assert.Contains("# Finals", _finals.Output[written..], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_skipped_runs_are_listed_when_the_model_server_is_gone()
    {
        await _finals.ScreenAsync(Wrappers);
        _finals.LoseModelServerAfterOneSession();

        FinalsDone done = Assert.IsType<FinalsDone>(await _finals.RunAsync(Wrappers, Wrapper.OpenCode));

        Assert.Contains("## Runs that stored nothing", done.Markdown, StringComparison.Ordinal);
        Assert.Contains(", repeat 2: ", done.Markdown, StringComparison.Ordinal);
        Assert.Contains(", repeat 3: ", done.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_finalist_gets_2_more_runs_of_both_halves_and_3_continuous_runs()
    {
        await _finals.ScreenAsync(Wrappers);

        FinalsDone done = Assert.IsType<FinalsDone>(await _finals.RunAsync(Wrappers, Wrapper.OpenCode));

        Assert.True(done.HasEveryRun);
        Assert.All(ScreenTickets.Names, ticket =>
        {
            Assert.Equal([1, 2, 3], _finals.ListRepeats(Wrapper.ClaudeCode, ReviewMethod.WithoutSkills, ticket));
            Assert.Equal([1, 2, 3], _finals.ListRepeats(Wrapper.ClaudeCode, ReviewMethod.Handoff, ticket));
            Assert.Equal([1, 2, 3], _finals.ListRepeats(Wrapper.ClaudeCode, ReviewMethod.Continuous, ticket));
        });
        Assert.Equal(done.Markdown, _finals.ReadRecord(FinalsReport.FileName));
    }

    [Fact]
    public async Task Assert_the_stages_and_finals_run_the_screen_tickets()
    {
        await _finals.ScreenAsync(Wrappers);
        await _finals.RunAsync(Wrappers, Wrapper.OpenCode);

        string[] screen = ["2-1-opening-hours", "3-1-tool-condition", "3-3-loan-limit", "4-1-reservation-queue"];
        IReadOnlyList<RunResult> runs = _finals.ReadRuns();
        Assert.All([runs.Where(run => run.Repeat == 1), runs.Where(run => run.Repeat > 1)], half =>
            Assert.Equal(screen, half.Select(run => run.Ticket).Distinct().Order(StringComparer.Ordinal)));
    }

    [Fact]
    public async Task Assert_a_finalist_without_subagents_runs_no_continuous_worker()
    {
        await _finals.ScreenAsync(Wrappers);

        Assert.IsType<FinalsDone>(await _finals.RunAsync(Wrappers, Wrapper.OpenCode));

        Assert.All(ScreenTickets.Names, ticket =>
        {
            Assert.Equal([1, 2, 3], _finals.ListRepeats(Wrapper.OpenCode, ReviewMethod.Handoff, ticket));
            Assert.Empty(_finals.ListRepeats(Wrapper.OpenCode, ReviewMethod.Continuous, ticket));
        });
    }

    [Fact]
    public async Task Assert_a_call_again_adds_only_the_missing_runs()
    {
        await _finals.ScreenAsync(Wrappers);
        await _finals.RunAsync(Wrappers, Wrapper.OpenCode);
        int first = _finals.Sessions;

        await _finals.RunAsync(Wrappers, Wrapper.OpenCode);
        int again = _finals.Sessions;
        _finals.DeleteRun(Wrapper.OpenCode, ReviewMethod.Handoff, repeat: 3);
        await _finals.RunAsync(Wrappers, Wrapper.OpenCode);

        Assert.Equal(first, again);
        Assert.Equal(again + 1, _finals.Sessions);
    }

    [Fact]
    public async Task Assert_a_model_and_half_without_a_passed_screen_run_is_skipped_and_named()
    {
        using MockFinals finals = new MockFinals([OneModel[0], ModelChoice.Parse("qwen3:8b")]);
        await finals.ScreenAsync(Wrappers);
        finals.Change(
            run => run.Setup.StartsWith("qwen3=8b@nothink+skills", StringComparison.Ordinal),
            run => run with { IsPassed = false });

        FinalsDone done = Assert.IsType<FinalsDone>(await finals.RunAsync(Wrappers, Wrapper.OpenCode));

        Assert.True(done.HasEveryRun);
        Assert.Contains(
            "- qwen3:8b@nothink with skills: no finalist passed a screen run.",
            done.Markdown,
            StringComparison.Ordinal);
        Assert.DoesNotContain("qwen3:8b@nothink without skills: no finalist", done.Markdown, StringComparison.Ordinal);
        string[] withSkills =
        [
            .. finals.ReadRuns()
                .Where(run => run.Setup.StartsWith("qwen3=8b@nothink+skills", StringComparison.Ordinal))
                .Where(run => run.Repeat > 1 || run.Setup.Contains("continuous", StringComparison.Ordinal))
                .Select(run => run.Setup),
        ];
        Assert.Empty(withSkills);
    }

    [Fact]
    public async Task Assert_the_finals_name_the_winners_without_and_with_skills_apart()
    {
        await _finals.ScreenAsync(Wrappers);
        await _finals.RunAsync(Wrappers, Wrapper.OpenCode);
        _finals.Follow(Wrapper.ClaudeCode, ReviewMethod.Handoff);
        _finals.Change(
            run => run.Is(Wrapper.ClaudeCode, ReviewMethod.WithoutSkills) && run.Repeat == 3,
            run => run with { IsPassed = false });

        FinalsDone done = Assert.IsType<FinalsDone>(await _finals.RunAsync(Wrappers, Wrapper.OpenCode));

        Assert.Equal("opencode\n", _finals.ReadRecord(StageRecords.WinnerFile));
        Assert.Equal("claude\n", _finals.ReadRecord(StageRecords.SkillsWinnerFile));
        Assert.Contains("Winner without skills: opencode", done.Markdown, StringComparison.Ordinal);
        Assert.Contains("Winner with skills: claude", done.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_winner_with_skills_is_taken_from_the_handoff_runs()
    {
        await _finals.ScreenAsync(Wrappers);
        await _finals.RunAsync(Wrappers, Wrapper.OpenCode);
        _finals.Follow(Wrapper.OpenCode, ReviewMethod.Handoff);
        _finals.Follow(Wrapper.ClaudeCode, ReviewMethod.Continuous);

        await _finals.RunAsync(Wrappers, Wrapper.OpenCode);

        Assert.Equal("opencode\n", _finals.ReadRecord(StageRecords.SkillsWinnerFile));
    }

    [Fact]
    public async Task Assert_a_half_with_a_missing_run_or_no_passed_run_keeps_its_record()
    {
        await _finals.ScreenAsync(Wrappers);
        await _finals.RunAsync(Wrappers, Wrapper.OpenCode);
        _finals.Change(
            run => run.Is(Wrapper.OpenCode, ReviewMethod.WithoutSkills)
                || run.Is(Wrapper.ClaudeCode, ReviewMethod.WithoutSkills),
            run => run with { IsPassed = false });
        _finals.Follow(Wrapper.OpenCode, ReviewMethod.Handoff);
        _finals.Follow(Wrapper.ClaudeCode, ReviewMethod.Handoff);
        _finals.WriteRecord(StageRecords.WinnerFile, "pi\n");
        _finals.WriteRecord(StageRecords.SkillsWinnerFile, "goose\n");
        _finals.DeleteRun(Wrapper.ClaudeCode, ReviewMethod.Handoff, repeat: 2);
        _finals.BreakSessions();

        FinalsDone done = Assert.IsType<FinalsDone>(await _finals.RunAsync(Wrappers, Wrapper.OpenCode));

        Assert.False(done.HasEveryRun);
        Assert.Equal("pi\n", _finals.ReadRecord(StageRecords.WinnerFile));
        Assert.Equal("goose\n", _finals.ReadRecord(StageRecords.SkillsWinnerFile));
        Assert.Contains("Winner without skills: none", done.Markdown, StringComparison.Ordinal);
        Assert.Contains("Winner with skills: none", done.Markdown, StringComparison.Ordinal);
    }

    private static string ReadScreenOrder(FinalsDone done) =>
        done.Markdown.Split("\n\n").SkipWhile(block => block != "## Screen order").ElementAt(1);
}
