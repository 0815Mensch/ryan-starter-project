using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

// What all wrappers with a home folder of their own do alike, seen through OpenCode.
public sealed class HomeFolderLaunchTests : IDisposable
{
    private readonly TemporaryFolder _home = TemporaryFolder.Create("wrapper-home");

    private readonly OpenCodeLaunch _launch = new OpenCodeLaunch();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Assert_a_wrapper_gets_the_turns_left_as_its_cap() =>
        Assert.Equal(new AtMost(7), _launch.LimitRequests(MockWrapperSession.CreateRequest()));

    [Fact]
    public void Assert_only_variables_of_the_runner_and_the_wrapper_reach_the_sandbox()
    {
        ProcessRequest command = _launch.Prepare(MockWrapperSession.CreateRequest(), _home.Path);

        Assert.Equal(MockWrapperSession.GitSettings, command.Environment["GIT_CONFIG_GLOBAL"]);
        Assert.Equal(MockWrapperSession.TempFolder, command.Environment["TMPDIR"]);
        Assert.DoesNotContain("PATH", command.Environment.Keys);
        Assert.Equal(TimeSpan.FromMinutes(3), command.TimeLimit);
    }

    [Fact]
    public void Assert_a_session_that_did_not_end_in_time_is_broken_as_timed_out()
    {
        SessionOutcome outcome = _launch.Read(new TimedOut(Output: "", Errors: "")).Outcome;

        Assert.True(Assert.IsType<Broken>(outcome).IsTimedOut);
    }

    [Fact]
    public void Assert_a_failure_code_is_a_wrapper_error_even_after_an_answer()
    {
        Finished failed = new Finished(ExitCode: 1, Output: Fixture.Read("opencode.jsonl"), Errors: "Lost.");

        Broken broken = Assert.IsType<Broken>(_launch.Read(failed).Outcome);

        Assert.False(broken.IsTimedOut);
        Assert.Contains("Lost.", broken.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_program_that_did_not_start_is_broken() =>
        Assert.IsType<Broken>(_launch.Read(new NotStarted("No such program.")).Outcome);
}
