using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ClaudeCodeLaunchTests : IDisposable
{
    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-launch");

    private readonly ClaudeCodeLaunch _launch = new ClaudeCodeLaunch();

    private string HomeFolder => Path.Combine(_work.Path, "home");

    private string TempFolder => Path.Combine(_work.Path, "tmp");

    private string GitSettings => Path.Combine(_work.Path, "git-settings");

    public void Dispose() => _work.Dispose();

    [Fact]
    public void Assert_claude_code_in_the_sandbox_gets_these_arguments_and_an_empty_config_folder()
    {
        ProcessRequest command = Prepare(CreateRequest());

        Assert.Equal("claude", command.FileName);
        Assert.Equal(
            [
                "-p",
                "--output-format", "stream-json",
                "--verbose",
                "--model", MockModelServer.Model,
                "--max-turns", "7",
                "--permission-mode", "bypassPermissions",
                "--setting-sources", "",
                "--strict-mcp-config",
                "--disable-slash-commands",
                "--tools", "Bash,Read,Edit,Write,Glob,Grep",
            ],
            command.Arguments);
        Assert.Equal(HomeFolder, command.Environment["CLAUDE_CONFIG_DIR"]);
        Assert.Empty(Directory.EnumerateFileSystemEntries(HomeFolder));
        Assert.Equal("1", command.Environment["CLAUDE_CODE_DISABLE_CLAUDE_MDS"]);
        Assert.Equal("1", command.Environment["CLAUDE_CODE_DISABLE_AUTO_MEMORY"]);
        Assert.Equal("Mend the shelf", command.Input);
        Assert.Equal(_work.Path, command.Folder);
        Assert.Equal(TimeSpan.FromMinutes(3), command.TimeLimit);
    }

    [Fact]
    public void Assert_claude_code_is_told_the_proxy_and_the_context_size()
    {
        ProcessRequest command = Prepare(CreateRequest());

        Assert.Equal("64000", command.Environment["CLAUDE_CODE_MAX_CONTEXT_TOKENS"]);
        Assert.Equal("http://host.docker.internal:11500", command.Environment["ANTHROPIC_BASE_URL"]);
        Assert.Equal("ollama", command.Environment["ANTHROPIC_AUTH_TOKEN"]);
        Assert.Equal("1", command.Environment["CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC"]);
    }

    [Theory]
    [InlineData("ANTHROPIC_DEFAULT_OPUS_MODEL")]
    [InlineData("ANTHROPIC_DEFAULT_SONNET_MODEL")]
    [InlineData("ANTHROPIC_DEFAULT_HAIKU_MODEL")]
    [InlineData("CLAUDE_CODE_SUBAGENT_MODEL")]
    public void Assert_subagents_of_a_local_setup_use_the_local_model(string variable) =>
        Assert.Equal(MockModelServer.Model, Prepare(CreateRequest()).Environment[variable]);

    [Theory]
    [InlineData("nothink")]
    [InlineData("think")]
    public void Assert_a_thinking_switch_is_not_passed_as_an_effort(string level) =>
        Assert.DoesNotContain("--effort", Prepare(CreateRequest(level)).Arguments);

    [Fact]
    public void Assert_an_effort_level_of_a_local_model_is_passed() =>
        Assert.Contains("--effort high", JoinArguments(CreateRequest("high")), StringComparison.Ordinal);

    [Fact]
    public void Assert_a_resumed_session_names_its_id_and_keeps_its_config_folder()
    {
        Prepare(CreateRequest());
        string earlier = Path.Combine(HomeFolder, "earlier.jsonl");
        File.WriteAllText(earlier, "{}");

        string arguments = JoinArguments(CreateRequest() with { ResumeId = "earlier" });

        Assert.EndsWith("--resume earlier", arguments, StringComparison.Ordinal);
        Assert.True(File.Exists(earlier), "The transcript that a resume reads is gone.");
    }

    [Fact]
    public void Assert_only_variables_of_the_runner_reach_the_sandbox()
    {
        ProcessRequest command = Prepare(CreateRequest());

        Assert.Equal(GitSettings, command.Environment["GIT_CONFIG_GLOBAL"]);
        Assert.Equal(TempFolder, command.Environment["TMPDIR"]);
        Assert.DoesNotContain("PATH", command.Environment.Keys);
        Assert.DoesNotContain("HOME", command.Environment.Keys);
    }

    [Fact]
    public void Assert_paths_of_windows_are_given_as_they_are_inside()
    {
        const string settings = @"C:\Users\oak\work\git-settings";
        SessionRequest request = CreateRequest() with
        {
            TempFolder = @"C:\Users\oak\work\tmp",
            ExtraEnvironment = new Dictionary<string, string> { ["GIT_CONFIG_GLOBAL"] = settings },
        };

        ProcessRequest command = Prepare(request);

        Assert.Equal("/c/Users/oak/work/git-settings", command.Environment["GIT_CONFIG_GLOBAL"]);
        Assert.Equal("/c/Users/oak/work/tmp", command.Environment["TMPDIR"]);
    }

    [Fact]
    public void Assert_a_session_without_skills_keeps_its_own_turn_cap() =>
        Assert.IsType<NoCap>(_launch.LimitRequests(CreateRequest()));

    [Fact]
    public void Assert_the_reply_and_the_session_id_are_read()
    {
        WrapperResult result = _launch.Read(MockReviewedRun.Finish("shelf", MockModelServer.Model, "Mended."));

        Assert.Equal(new WrapperResult(new Completed("Mended."), SessionId: "shelf"), result);
    }

    [Fact]
    public void Assert_the_turn_cap_of_claude_code_is_read() =>
        Assert.Equal(
            new ModelFailed(FailReason.TurnCap),
            _launch.Read(MockSessions.ReadFixture("turn-cap.jsonl")).Outcome);

    [Fact]
    public void Assert_a_usage_limit_in_the_output_of_a_local_session_stops_instead_of_waiting() =>
        Assert.IsType<Broken>(_launch.Read(MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp)).Outcome);

    private ProcessRequest Prepare(SessionRequest request) => _launch.Prepare(request, HomeFolder);

    private string JoinArguments(SessionRequest request) => string.Join(' ', Prepare(request).Arguments);

    private SessionRequest CreateRequest(string level = "nothink") => new SessionRequest(
        Folder: _work.Path,
        TempFolder: TempFolder,
        Model: new ModelChoice(MockModelServer.Model, level),
        ExactModel: $"{MockModelServer.Model}@{MockModelServer.Digest}",
        Role: Role.Writer,
        Prompt: "Mend the shelf",
        ResumeId: "",
        TurnsLeft: 7,
        TimeLeft: TimeSpan.FromMinutes(3),
        ExtraEnvironment: new Dictionary<string, string> { ["GIT_CONFIG_GLOBAL"] = GitSettings },
        SettingsFile: "settings-of-the-guard.json",
        Skills: SkillSet.None)
    {
        ContextSize = MockModelServer.ContextSize,
    };
}
