using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class FinalsFallbackTests(FallbackFixture stored) : IClassFixture<FallbackFixture>, IDisposable
{
    private const string Apart = "Without skills, apart from the figures above:";

    private const int SessionsOfASelfReviewedRun = 2;

    private static readonly Wrapper[] Wrappers = FinalsFixture.Wrappers;

    private readonly MockFinals _finals = new MockFinals(FinalsFixture.OneModel);

    private readonly MockFinals _twoModelFinals = new MockFinals(FallbackFixture.TwoModels);

    public void Dispose()
    {
        _finals.Dispose();
        _twoModelFinals.Dispose();
    }

    [Fact]
    public void Assert_finals_runs_that_fail_nearly_everything_by_handoff_run_3_times_without_skills() =>
        Assert.All(ScreenTickets.Names, ticket =>
        {
            MockFinals finals = stored.ClaudeFailed;
            Assert.Equal([1, 2, 3], finals.ListRepeats(Wrapper.ClaudeCode, ReviewMethod.WithoutSkills, ticket));
            Assert.Empty(finals.ListRepeats(Wrapper.OpenCode, ReviewMethod.WithoutSkills, ticket));
        });

    [Fact]
    public async Task Assert_continuous_runs_that_fail_nearly_everything_bring_the_fallback_once()
    {
        stored.CopyFinalsTo(_finals);
        _finals.Fail(run => run.Is(Wrapper.ClaudeCode, ReviewMethod.Continuous));
        _finals.Fail(run => run.Is(Wrapper.ClaudeCode, ReviewMethod.Handoff) && run.Repeat > 1);

        await FallbackFixture.RunFinalsAsync(_finals);

        Assert.All(ScreenTickets.Names, ticket => Assert.Equal(
            [1, 2, 3],
            _finals.ListRepeats(Wrapper.ClaudeCode, ReviewMethod.WithoutSkills, ticket)));
    }

    [Fact]
    public async Task Assert_a_second_call_makes_no_fallback_run_twice()
    {
        _finals.CopyResultsOf(stored.ClaudeFailed);

        await FallbackFixture.RunFinalsAsync(_finals);

        Assert.Equal(0, _finals.Sessions);
    }

    [Fact]
    public async Task Assert_a_skipped_model_gets_no_fallback_in_the_finals()
    {
        stored.CopyTwoModelScreenTo(_twoModelFinals);
        _twoModelFinals.Fail(FallbackFixture.IsQwen);

        await FallbackFixture.RunFinalsAsync(_twoModelFinals);

        Assert.DoesNotContain(
            _twoModelFinals.ReadRuns(),
            run => !Setup.FromFolderName(run.Setup).UsesSkills);
    }

    [Fact]
    public async Task Assert_the_screens_run_without_skills_counts_as_the_first_of_3()
    {
        _twoModelFinals.CopyResultsOf(stored.ClaudeFailedOnQwensScreen);
        _twoModelFinals.Fail(run => FallbackFixture.IsQwen(run) && run.Is(Wrapper.ClaudeCode, ReviewMethod.Handoff));

        await FallbackFixture.RunFinalsAsync(_twoModelFinals);

        Assert.Equal(2 * ScreenTickets.Names.Count * SessionsOfASelfReviewedRun, _twoModelFinals.Sessions);
        Assert.All(ScreenTickets.Names, ticket => Assert.Equal(
            [1, 2, 3],
            _twoModelFinals.ListRepeats(Wrapper.ClaudeCode, ReviewMethod.WithoutSkills, ticket)));
    }

    [Fact]
    public void Assert_the_finals_report_shows_the_runs_without_skills_apart_and_picks_no_winner_from_them()
    {
        FinalsDone done = stored.ClaudeFailedDone;

        string section = ReadSection(done, "claude with gpt-oss:20b@nothink");
        string apart = section.Split(Apart)[1];
        Assert.Contains("| Figure | Without skills |", apart, StringComparison.Ordinal);
        Assert.Contains("| Passed | 12 of 12 |", apart, StringComparison.Ordinal);
        Assert.DoesNotContain(Apart, ReadSection(done, "opencode with gpt-oss:20b@nothink"), StringComparison.Ordinal);
        Assert.Contains("Winner: opencode", done.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_finals_report_shows_a_skipped_models_screen_runs_without_skills()
    {
        stored.CopyTwoModelScreenTo(_twoModelFinals);
        _twoModelFinals.Fail(FallbackFixture.IsQwen);
        await _twoModelFinals.ScreenAsync(Wrappers);

        FinalsDone done = await FallbackFixture.RunFinalsAsync(_twoModelFinals);

        string apart = ReadSection(done, "claude with qwen3:8b@nothink").Split(Apart)[1];
        Assert.Contains("| Passed | 4 of 4 |", apart, StringComparison.Ordinal);
        Assert.Contains(
            "- qwen3:8b@nothink: no finalist passed a screen run.",
            done.Markdown,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_finals_report_shows_a_screen_only_fallback_with_1_run_per_ticket()
    {
        FinalsDone done = stored.ClaudeFailedOnQwensScreenDone;

        string apart = ReadSection(done, "claude with qwen3:8b@nothink").Split(Apart)[1];
        Assert.Contains("| Passed | 4 of 4 |", apart, StringComparison.Ordinal);
        Assert.True(done.HasEveryRun);
    }

    [Fact]
    public async Task Assert_runs_without_skills_change_no_order_and_no_finalist()
    {
        stored.CopyScreenTo(_finals);
        _finals.Fail(run => run.Is(Wrapper.ClaudeCode, ReviewMethod.Handoff));
        await _finals.ScreenAsync(Wrappers);

        FinalsDone done = await FallbackFixture.RunFinalsAsync(_finals);

        Assert.Contains("1. opencode: 4 of 4 counted", done.Markdown, StringComparison.Ordinal);
        Assert.Contains("2. claude: 0 of 4 counted", done.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_finals_say_why_a_wrapper_that_cannot_resume_has_no_runs_without_skills()
    {
        stored.CopyFinalsTo(_finals);
        FallbackFixture.FailHandoff(_finals, Wrapper.OpenCode);

        FinalsDone done = await FallbackFixture.RunFinalsAsync(_finals);

        Assert.True(done.HasEveryRun);
        Assert.DoesNotContain(_finals.ReadRuns(), run => !Setup.FromFolderName(run.Setup).UsesSkills);
        Assert.DoesNotContain(Apart, done.Markdown, StringComparison.Ordinal);
        Assert.Contains(
            "## Not run without skills\n\n- gpt-oss=20b@nothink+skills~opencode: fails nearly everything with "
                + "skills, and is not run without them. Not built yet",
            done.Markdown,
            StringComparison.Ordinal);
    }

    private static string ReadSection(FinalsDone done, string heading) =>
        done.Markdown.Split("\n\n## ").Single(section => section.StartsWith(heading, StringComparison.Ordinal));
}
