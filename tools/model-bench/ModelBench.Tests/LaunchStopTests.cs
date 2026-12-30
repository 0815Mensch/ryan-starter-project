using System.Runtime.Versioning;
using ModelBench.Copies;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class LaunchStopTests : IDisposable
{
    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-launch-stop");

    public void Dispose() => _work.Dispose();

    [Theory]
    [UnsupportedOSPlatform("windows")]
    [InlineData(Role.Writer, SkillSet.None, LaunchMode.WithoutSkills)]
    [InlineData(Role.Writer, SkillSet.WithoutSubagents, LaunchMode.Handoff)]
    [InlineData(Role.Writer, SkillSet.Full, LaunchMode.Continuous)]
    [InlineData(Role.Judge, SkillSet.None, LaunchMode.Judging)]
    public async Task Assert_a_session_that_starts_differently_is_stopped_at_once(
        Role role,
        SkillSet skills,
        LaunchMode mode)
    {
        string differing = MockLaunch.FormatDifferingInit(MockLaunch.Expect(mode));

        SessionRun run = await RunMockClaudeAsync($"echo '{differing}'; sleep 20", role, skills);

        Assert.IsType<CutShort>(run.Process);
        Assert.Equal(
            new Broken($"Claude Code did not start as expected ({mode}): agents +web-fetch."),
            run.Outcome);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_only_the_first_start_message_of_a_session_is_judged()
    {
        LaunchSurface surface = MockLaunch.Expect(LaunchMode.WithoutSkills);
        string script = $"echo '{MockLaunch.FormatInit(surface)}'; "
            + $"echo '{MockLaunch.FormatDifferingInit(surface)}'; sleep 1; echo done";

        SessionRun run = await RunMockClaudeAsync(script, Role.Writer, SkillSet.None);

        Assert.EndsWith("done\n", Assert.IsType<Finished>(run.Process).Output, StringComparison.Ordinal);
        Assert.Empty(run.LaunchDifference);
    }

    [Fact]
    public async Task Assert_a_local_claude_code_session_goes_on_after_the_expected_start()
    {
        LaunchSurface expected = MockLaunch.ExpectInSandbox(LaunchMode.WithoutSkills);

        ProcessRequest command = await RunForLocalCommandAsync();

        Assert.False(command.IsLastLine(MockLaunch.FormatInit(expected)));
    }

    [Fact]
    public async Task Assert_a_local_claude_code_session_is_stopped_at_a_differing_start()
    {
        LaunchSurface expected = MockLaunch.ExpectInSandbox(LaunchMode.WithoutSkills);

        ProcessRequest command = await RunForLocalCommandAsync();

        Assert.True(command.IsLastLine(MockLaunch.FormatDifferingInit(expected)));
    }

    private static async Task<ProcessRequest> RunForLocalCommandAsync()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync("gpt-oss:20b");
        await run.RunToResultAsync();
        return Assert.Single(run.Sandbox.Commands);
    }

    [UnsupportedOSPlatform("windows")]
    private Task<SessionRun> RunMockClaudeAsync(string script, Role role, SkillSet skills)
    {
        Dictionary<string, string> environment = MockClaude.Write(_work.Path, script);
        return new ClaudeSessions(environment).RunAsync(new SessionRequest(
            Folder: _work.Path,
            TempFolder: _work.Path,
            Model: new ModelChoice("haiku", "low"),
            ExactModel: "claude-haiku-5-5",
            Role: role,
            Prompt: "Sort the shelf.",
            ResumeId: "",
            TurnsLeft: 1,
            TimeLeft: TimeSpan.FromMinutes(1),
            ExtraEnvironment: new Dictionary<string, string>(),
            SettingsFile: "",
            Skills: skills));
    }
}
