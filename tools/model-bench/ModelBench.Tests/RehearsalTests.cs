using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class RehearsalTests : IDisposable
{
    private static readonly RehearsalPlan Plan = new RehearsalPlan(
        ModelChoice.Parse("gpt-oss:20b"),
        new Ticket(Name: "3-1-tool-condition", Tier: 3, Folder: "tool-condition"),
        new Limits(Turns: 5, SessionMinutes: 3, BuildMinutes: 10),
        ResultsFolder: "rehearsal-results");

    private readonly StringWriter _output = new StringWriter();

    private readonly List<Setup> _run = [];

    public enum Verdict
    {
        Passed,
        Failed,
    }

    public void Dispose() => _output.Dispose();

    [Fact]
    public void Assert_a_rehearsal_has_one_run_for_every_wrapper_and_skill_mode_it_supports()
    {
        string[] expected =
        [
            "gpt-oss=20b@nothink",
            "gpt-oss=20b@nothink+skills",
            "gpt-oss=20b@nothink+skills-continuous",
            "gpt-oss=20b@nothink~opencode",
            "gpt-oss=20b@nothink+skills~opencode",
            "gpt-oss=20b@nothink~codex",
            "gpt-oss=20b@nothink+skills~codex",
            "gpt-oss=20b@nothink~pi",
            "gpt-oss=20b@nothink+skills~pi",
            "gpt-oss=20b@nothink~qwen",
            "gpt-oss=20b@nothink+skills~qwen",
            "gpt-oss=20b@nothink~goose",
            "gpt-oss=20b@nothink+skills~goose",
        ];

        Assert.Equal(expected, Plan.Setups.Select(setup => setup.FolderName));
    }

    [Theory]
    [InlineData(FailReason.None, Verdict.Passed)]
    [InlineData(FailReason.TurnCap, Verdict.Passed)]
    [InlineData(FailReason.TimeCap, Verdict.Passed)]
    [InlineData(FailReason.ContextLimit, Verdict.Passed)]
    [InlineData(FailReason.BuildTimeLimit, Verdict.Passed)]
    [InlineData(FailReason.HiddenTestsFailed, Verdict.Passed)]
    [InlineData(FailReason.CheckFailed, Verdict.Passed)]
    [InlineData(FailReason.OutsidePath, Verdict.Passed)]
    [InlineData(FailReason.ModelError, Verdict.Failed)]
    [InlineData(FailReason.WrapperError, Verdict.Failed)]
    public async Task Assert_a_stored_run_passes_unless_the_wrapper_or_the_model_server_broke(
        FailReason reason,
        Verdict expected)
    {
        bool haveAllPassed = await RehearseAsync(_ => StoredAs(reason));

        Assert.Equal(expected, haveAllPassed ? Verdict.Passed : Verdict.Failed);
    }

    [Fact]
    public async Task Assert_a_stored_run_in_which_the_model_gave_no_output_fails()
    {
        bool haveAllPassed = await RehearseAsync(_ => StoredAs(FailReason.TurnCap, outputTokens: 0));

        Assert.False(haveAllPassed);
        Assert.Contains("the model gave no output (TurnCap)", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_setup_that_stops_waits_or_throws_does_not_stop_the_rest()
    {
        bool haveAllPassed = await RehearseAsync(setup => setup.FolderName switch
        {
            "gpt-oss=20b@nothink" => new Stopped("The wrapper did not start."),
            "gpt-oss=20b@nothink+skills" => new Waiting(DateTimeOffset.UnixEpoch),
            "gpt-oss=20b@nothink~pi" => throw new InvalidOperationException("The model is not pulled."),
            _ => StoredAs(FailReason.None),
        });

        Assert.False(haveAllPassed);
        Assert.Equal(Plan.Setups, _run);
    }

    [Fact]
    public async Task Assert_no_setup_follows_one_whose_sandbox_is_still_there()
    {
        await Assert.ThrowsAsync<SandboxLeftException>(
            () => RehearseAsync(_ => throw new SandboxLeftException("still there")));

        Assert.Single(_run);
    }

    [Fact]
    public async Task Assert_the_summary_names_every_setup_with_its_outcome()
    {
        await RehearseAsync(setup => setup.FolderName == "gpt-oss=20b@nothink~opencode"
            ? new Stopped("The wrapper did not start.\nThe whole build log.")
            : StoredAs(FailReason.HiddenTestsFailed));

        string summary = _output.ToString().Split("Summary:")[1];
        Assert.Contains("passed  claude, without skills", summary, StringComparison.Ordinal);
        Assert.Contains("passed  claude, with skills, continuous worker", summary, StringComparison.Ordinal);
        Assert.Contains("passed  codex, with skills, handoff", summary, StringComparison.Ordinal);
        Assert.Contains(
            "failed  opencode, without skills: Stopped, nothing stored: The wrapper did not start.",
            summary,
            StringComparison.Ordinal);
        Assert.Contains("12 of 13 setups passed.", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("The whole build log.", summary, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_drive_below_the_floor_stops_the_rehearsal_at_once()
    {
        await Assert.ThrowsAsync<DiskFullException>(
            () => RehearseAsync(_ => throw new DiskFullException("No room.")));

        Assert.Single(_run);
    }

    private static Stored StoredAs(FailReason reason, long outputTokens = 7)
    {
        TokenCount used = TokenCount.Zero with { Output = outputTokens };
        return new Stored(StageReportFixtures.Template with
        {
            IsPassed = reason == FailReason.None,
            Reason = reason,
            Usage = [new RoleUsage(Role.Writer, "gpt-oss:20b", used)],
        });
    }

    private Task<bool> RehearseAsync(Func<Setup, TicketRunOutcome> run) =>
        new Rehearsal(Plan, _output).RunAsync(setup =>
        {
            _run.Add(setup);
            return Task.FromResult(run(setup));
        });
}
