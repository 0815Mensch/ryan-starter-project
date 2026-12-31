using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class FinalsFallbackTests : IDisposable
{
    private const string Apart = "Without skills, apart from the figures above:";

    private const int SessionsOfASelfReviewedRun = 2;

    private static readonly Wrapper[] Wrappers = [Wrapper.ClaudeCode, Wrapper.OpenCode];

    private static readonly ModelChoice[] TwoModels =
        [ModelChoice.Parse("gpt-oss:20b"), ModelChoice.Parse("qwen3:8b")];

    private readonly MockFinals _finals = new MockFinals([TwoModels[0]]);

    private readonly MockFinals _twoModelFinals = new MockFinals(TwoModels);

    public void Dispose()
    {
        _finals.Dispose();
        _twoModelFinals.Dispose();
    }

    [Fact]
    public async Task Assert_finals_runs_that_fail_nearly_everything_by_handoff_run_3_times_without_skills()
    {
        await RunWithHandoffFailingAsync(Wrapper.ClaudeCode);

        Assert.All(ScreenTickets.Names, ticket =>
        {
            Assert.Equal([1, 2, 3], _finals.ListRepeats(Wrapper.ClaudeCode, ReviewMethod.WithoutSkills, ticket));
            Assert.Empty(_finals.ListRepeats(Wrapper.OpenCode, ReviewMethod.WithoutSkills, ticket));
        });
    }

    [Fact]
    public async Task Assert_continuous_runs_that_fail_nearly_everything_bring_the_fallback_once()
    {
        await _finals.ScreenFollowedAsync(Wrappers);
        await RunFinalsAsync(_finals);
        _finals.Fail(run => run.Is(Wrapper.ClaudeCode, ReviewMethod.Continuous));
        _finals.Fail(run => run.Is(Wrapper.ClaudeCode, ReviewMethod.Handoff) && run.Repeat > 1);

        await RunFinalsAsync(_finals);

        Assert.All(ScreenTickets.Names, ticket => Assert.Equal(
            [1, 2, 3],
            _finals.ListRepeats(Wrapper.ClaudeCode, ReviewMethod.WithoutSkills, ticket)));
    }

    [Fact]
    public async Task Assert_a_second_call_makes_no_fallback_run_twice()
    {
        await RunWithHandoffFailingAsync(Wrapper.ClaudeCode);
        int sessions = _finals.Sessions;

        await RunFinalsAsync(_finals);

        Assert.Equal(sessions, _finals.Sessions);
    }

    [Fact]
    public async Task Assert_a_skipped_model_gets_no_fallback_in_the_finals()
    {
        await _twoModelFinals.ScreenFollowedAsync(Wrappers);
        _twoModelFinals.Fail(IsQwen);

        await RunFinalsAsync(_twoModelFinals);

        Assert.DoesNotContain(
            _twoModelFinals.ReadRuns(),
            run => !Setup.FromFolderName(run.Setup).UsesSkills);
    }

    [Fact]
    public async Task Assert_the_screens_run_without_skills_counts_as_the_first_of_3()
    {
        await ScreenWithClaudeFailingOnQwenAsync();
        await RunFinalsAsync(_twoModelFinals);
        _twoModelFinals.Fail(run => IsQwen(run) && run.Is(Wrapper.ClaudeCode, ReviewMethod.Handoff));
        int sessions = _twoModelFinals.Sessions;

        await RunFinalsAsync(_twoModelFinals);

        Assert.Equal(sessions + 2 * ScreenTickets.Names.Count * SessionsOfASelfReviewedRun, _twoModelFinals.Sessions);
        Assert.All(ScreenTickets.Names, ticket => Assert.Equal(
            [1, 2, 3],
            _twoModelFinals.ListRepeats(Wrapper.ClaudeCode, ReviewMethod.WithoutSkills, ticket)));
    }

    [Fact]
    public async Task Assert_the_finals_report_shows_the_runs_without_skills_apart_and_picks_no_winner_from_them()
    {
        FinalsDone done = await RunWithHandoffFailingAsync(Wrapper.ClaudeCode);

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
        await _twoModelFinals.ScreenFollowedAsync(Wrappers);
        _twoModelFinals.Fail(IsQwen);
        await _twoModelFinals.ScreenAsync(Wrappers);

        FinalsDone done = await RunFinalsAsync(_twoModelFinals);

        string apart = ReadSection(done, "claude with qwen3:8b@nothink").Split(Apart)[1];
        Assert.Contains("| Passed | 4 of 4 |", apart, StringComparison.Ordinal);
        Assert.Contains(
            "- qwen3:8b@nothink: no finalist passed a screen run.",
            done.Markdown,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_finals_report_shows_a_screen_only_fallback_with_1_run_per_ticket()
    {
        await ScreenWithClaudeFailingOnQwenAsync();

        FinalsDone done = await RunFinalsAsync(_twoModelFinals);

        string apart = ReadSection(done, "claude with qwen3:8b@nothink").Split(Apart)[1];
        Assert.Contains("| Passed | 4 of 4 |", apart, StringComparison.Ordinal);
        Assert.True(done.HasEveryRun);
    }

    [Fact]
    public async Task Assert_runs_without_skills_change_no_order_and_no_finalist()
    {
        await _finals.ScreenFollowedAsync(Wrappers);
        _finals.Fail(run => run.Is(Wrapper.ClaudeCode, ReviewMethod.Handoff));
        await _finals.ScreenAsync(Wrappers);

        FinalsDone done = await RunFinalsAsync(_finals);

        Assert.Contains("1. opencode: 4 of 4 counted", done.Markdown, StringComparison.Ordinal);
        Assert.Contains("2. claude: 0 of 4 counted", done.Markdown, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_finals_say_why_a_wrapper_that_cannot_resume_has_no_runs_without_skills()
    {
        FinalsDone done = await RunWithHandoffFailingAsync(Wrapper.OpenCode);

        Assert.True(done.HasEveryRun);
        Assert.DoesNotContain(_finals.ReadRuns(), run => !Setup.FromFolderName(run.Setup).UsesSkills);
        Assert.DoesNotContain(Apart, done.Markdown, StringComparison.Ordinal);
        Assert.Contains(
            "## Not run without skills\n\n- gpt-oss=20b@nothink+skills~opencode: fails nearly everything with "
                + "skills, and is not run without them. Not built yet",
            done.Markdown,
            StringComparison.Ordinal);
    }

    private static bool IsQwen(RunResult run) => run.Setup.StartsWith("qwen3=8b", StringComparison.Ordinal);

    private static string ReadSection(FinalsDone done, string heading) =>
        done.Markdown.Split("\n\n## ").Single(section => section.StartsWith(heading, StringComparison.Ordinal));

    private static async Task<FinalsDone> RunFinalsAsync(MockFinals finals) =>
        Assert.IsType<FinalsDone>(await finals.RunAsync(Wrappers, Wrapper.OpenCode));

    private async Task<FinalsDone> RunWithHandoffFailingAsync(Wrapper wrapper)
    {
        await _finals.ScreenFollowedAsync(Wrappers);
        await RunFinalsAsync(_finals);
        _finals.Fail(run => run.Is(wrapper, ReviewMethod.Handoff)
            && !(run.Repeat == 1 && ScreenTickets.Names.Take(2).Contains(run.Ticket, StringComparer.Ordinal)));
        return await RunFinalsAsync(_finals);
    }

    private async Task ScreenWithClaudeFailingOnQwenAsync()
    {
        await _twoModelFinals.ScreenFollowedAsync(Wrappers);
        _twoModelFinals.Fail(run => IsQwen(run) && run.Is(Wrapper.ClaudeCode, ReviewMethod.Handoff));
        await _twoModelFinals.ScreenAsync(Wrappers);
    }
}
