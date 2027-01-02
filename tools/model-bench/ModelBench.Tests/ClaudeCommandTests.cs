using System.Diagnostics;
using System.Runtime.Versioning;
using ModelBench.Copies;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ClaudeCommandTests : IDisposable
{
    private const string Prompt = "Mend the shelf: ä €";

    private const string TempFolder = "/work/tmp";

    private const string GitSettings = "/work/git-settings";

    private const string SettingsFile = "/runs/guard/settings.json";

    private const string TokenValue = "mock-access-token";

    private static readonly Dictionary<string, string> AccessTokens = new Dictionary<string, string>
    {
        ["GH_TOKEN"] = TokenValue,
        ["GITHUB_TOKEN"] = TokenValue,
        ["AWS_SECRET_ACCESS_KEY"] = TokenValue,
        ["CLOUDSDK_AUTH_ACCESS_TOKEN"] = TokenValue,
        ["TOOLSHED_LOGIN"] = TokenValue,
    };

    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);

    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-session");

    private readonly TemporaryFolder _programs = TemporaryFolder.Create("test-programs");

    public void Dispose()
    {
        _work.Dispose();
        _programs.Dispose();
    }

    [Theory]
    [InlineData(Role.Writer)]
    [InlineData(Role.Reviewer)]
    public void Assert_a_bare_session_gets_only_the_listed_tools(Role role)
    {
        ProcessRequest command = Build(CreateRequest() with { Role = role });

        Assert.Equal("Bash,Read,Edit,Write,Glob,Grep,TodoWrite", ReadOption(command, "--tools"));
    }

    [Fact]
    public void Assert_the_judge_gets_no_tools()
    {
        ProcessRequest command = Build(CreateRequest() with { Role = Role.Judge });

        Assert.Equal("", ReadOption(command, "--tools"));
    }

    [Fact]
    public void Assert_user_settings_and_mcp_are_left_out()
    {
        ProcessRequest command = Build(CreateRequest());

        Assert.Equal("", ReadOption(command, "--setting-sources"));
        Assert.Contains("--strict-mcp-config", command.Arguments);
        Assert.Equal("acceptEdits", ReadOption(command, "--permission-mode"));
        Assert.Equal(SettingsFile, ReadOption(command, "--settings"));
    }

    [Fact]
    public void Assert_a_session_starts_no_shared_build_server()
    {
        ProcessRequest command = Build(CreateRequest());

        Assert.Equal("1", command.Environment["MSBUILDDISABLENODEREUSE"]);
        Assert.Equal("false", command.Environment["UseSharedCompilation"]);
    }

    [Fact]
    public void Assert_slash_commands_are_off_without_skills() =>
        Assert.Contains("--disable-slash-commands", Build(CreateRequest()).Arguments);

    [Fact]
    public void Assert_a_skilled_session_loads_the_skills_and_subagents_and_no_plugin()
    {
        ProcessRequest command = Build(CreateRequest() with { Skills = SkillSet.Full });

        Assert.Equal("Bash,Read,Edit,Write,Glob,Grep,TodoWrite,Skill,Agent", ReadOption(command, "--tools"));
        Assert.Equal("project", ReadOption(command, "--setting-sources"));
        Assert.Contains("--strict-mcp-config", command.Arguments);
        Assert.DoesNotContain("--disable-slash-commands", command.Arguments);
        Assert.DoesNotContain("CLAUDE_CODE_DISABLE_CLAUDE_MDS", command.Environment.Keys);
        Assert.Equal("1", command.Environment["CLAUDE_CODE_DISABLE_BUNDLED_SKILLS"]);
        Assert.Equal("1", command.Environment["CLAUDE_CODE_DISABLE_AUTO_MEMORY"]);
    }

    [Fact]
    public void Assert_a_handoff_session_has_no_subagent_tool()
    {
        ProcessRequest command = Build(CreateRequest() with { Skills = SkillSet.WithoutSubagents });

        Assert.Equal("Bash,Read,Edit,Write,Glob,Grep,TodoWrite,Skill", ReadOption(command, "--tools"));
        Assert.Equal("project", ReadOption(command, "--setting-sources"));
        Assert.DoesNotContain("--disable-slash-commands", command.Arguments);
        Assert.DoesNotContain("--forward-subagent-text", command.Arguments);
        Assert.DoesNotContain("CLAUDE_CODE_DISABLE_CLAUDE_MDS", command.Environment.Keys);
        Assert.DoesNotContain("CLAUDE_CODE_SUBAGENT_MODEL", command.Environment.Keys);
    }

    [Fact]
    public void Assert_subagents_of_a_claude_writer_run_on_its_model()
    {
        ProcessRequest skilled = Build(CreateRequest() with { Skills = SkillSet.Full });
        ProcessRequest bare = Build(CreateRequest());

        Assert.Equal("claude-haiku-5-5", skilled.Environment["CLAUDE_CODE_SUBAGENT_MODEL"]);
        Assert.Equal("1", skilled.Environment["CLAUDE_CODE_SUBAGENT_MODEL_FORCE"]);
        Assert.Contains("--forward-subagent-text", skilled.Arguments);
        Assert.DoesNotContain("CLAUDE_CODE_SUBAGENT_MODEL", bare.Environment.Keys);
        Assert.DoesNotContain("--forward-subagent-text", bare.Arguments);
    }

    [Fact]
    public void Assert_the_session_runs_the_exact_model_within_its_limits()
    {
        ProcessRequest command = Build(CreateRequest());

        Assert.Equal("claude-haiku-5-5", ReadOption(command, "--model"));
        Assert.Equal("high", ReadOption(command, "--effort"));
        Assert.Equal("7", ReadOption(command, "--max-turns"));
        Assert.Equal(LongestWait, command.TimeLimit);
        Assert.Equal(_work.Path, command.Folder);
    }

    [Fact]
    public void Assert_a_claude_model_is_not_sent_to_a_local_server() =>
        Assert.DoesNotContain("ANTHROPIC_BASE_URL", Build(CreateRequest()).Environment.Keys);

    [Fact]
    public void Assert_only_a_resumed_session_names_its_id()
    {
        ProcessRequest resumed = Build(CreateRequest() with { ResumeId = "earlier-session" });

        Assert.Equal("earlier-session", ReadOption(resumed, "--resume"));
        Assert.DoesNotContain("--resume", Build(CreateRequest()).Arguments);
    }

    [Theory]
    [InlineData(SkillSet.None)]
    [InlineData(SkillSet.WithoutSubagents)]
    [InlineData(SkillSet.Full)]
    public void Assert_a_session_fetches_no_feature_flags(SkillSet skills)
    {
        ProcessRequest command = Build(CreateRequest() with { Skills = skills });

        Assert.Equal("1", command.Environment["CLAUDE_CODE_DISABLE_FEATURE_FLAGS"]);
    }

    [Theory]
    [InlineData(SkillSet.None)]
    [InlineData(SkillSet.WithoutSubagents)]
    [InlineData(SkillSet.Full)]
    public void Assert_a_session_replaces_no_file_mention_with_the_file(SkillSet skills)
    {
        ProcessRequest command = Build(CreateRequest() with { Skills = skills });

        Assert.Equal("1", command.Environment["CLAUDE_CODE_DISABLE_FILE_MENTIONS"]);
    }

    [Fact]
    public void Assert_temporary_files_go_to_the_work_folder()
    {
        ProcessRequest command = Build(CreateRequest(), ("TMPDIR", "/tmp"), ("TEMP", "/tmp"));

        Assert.All(["TMPDIR", "TEMP", "TMP"], name => Assert.Equal(TempFolder, command.Environment[name]));
    }

    [Fact]
    public void Assert_an_own_folder_holds_the_first_programs_and_the_temporary_files()
    {
        OwnFolder own = new OwnFolder(Programs: "/guard/programs", Temp: "/guard/tmp");

        ProcessRequest command = Build(CreateRequest() with { OwnFolder = own }, ("PATH", "/usr/bin"));

        Assert.All(["TMPDIR", "TEMP", "TMP"], name => Assert.Equal(own.Temp, command.Environment[name]));
        Assert.Equal($"{own.Programs}{Path.PathSeparator}/usr/bin", command.Environment["PATH"]);
    }

    [Fact]
    public void Assert_claude_and_git_variables_are_removed()
    {
        ProcessRequest command = Build(
            CreateRequest(),
            ("CLAUDE_CONFIG_DIR", "/home/user"),
            ("CLAUDECODE", "1"),
            ("anthropic_model", "opus"),
            ("GIT_DIR", "/home/user/.git"),
            ("GIT_CONFIG_GLOBAL", "/home/user/.gitconfig"),
            ("LANG", "C.UTF-8"));

        string[] removed = ["CLAUDE_CONFIG_DIR", "CLAUDECODE", "anthropic_model", "GIT_DIR"];
        Assert.Empty(command.Environment.Keys.Intersect(removed));
        Assert.Equal("C.UTF-8", command.Environment["LANG"]);
        Assert.Equal(GitSettings, command.Environment["GIT_CONFIG_GLOBAL"]);
        Assert.Equal("1", command.Environment["CLAUDE_CODE_DISABLE_CLAUDE_MDS"]);
        Assert.Equal("1", command.Environment["CLAUDE_CODE_DISABLE_AUTO_MEMORY"]);
        Assert.Equal("1", command.Environment["CLAUDE_CODE_DISABLE_BACKGROUND_TASKS"]);
    }

    [Fact]
    public void Assert_access_tokens_are_removed()
    {
        ProcessRequest command = ClaudeCommand.Build(CreateRequest(), AccessTokens);

        Assert.Empty(command.Environment.Keys.Intersect(AccessTokens.Keys));
    }

    [Theory]
    [InlineData("HOME")]
    [InlineData("USERPROFILE")]
    [InlineData("AppData")]
    [InlineData("HTTPS_PROXY")]
    [InlineData("https_proxy")]
    [InlineData("NODE_EXTRA_CA_CERTS")]
    public void Assert_what_sign_in_needs_is_kept(string variable) =>
        Assert.Equal("kept", Build(CreateRequest(), (variable, "kept")).Environment[variable]);

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_a_program_the_session_starts_gets_no_access_token()
    {
        string received = Path.Combine(_programs.Path, "variables");
        Dictionary<string, string> environment =
            new Dictionary<string, string>([.. WriteMockClaude($"sh -c env > '{received}'"), .. AccessTokens]);

        await new ClaudeSessions(environment).RunAsync(CreateRequest());

        string variables = await File.ReadAllTextAsync(received, TestContext.Current.CancellationToken);
        Assert.Contains($"TMPDIR={TempFolder}", variables, StringComparison.Ordinal);
        Assert.DoesNotContain(TokenValue, variables, StringComparison.Ordinal);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_the_prompt_goes_in_as_utf8_input()
    {
        string received = Path.Combine(_programs.Path, "prompt");
        string session = Path.Combine(_programs.Path, "session.jsonl");
        string recorded = await File.ReadAllTextAsync(RecordedSession, TestContext.Current.CancellationToken);
        TestFile.Write(
            session,
            MockLaunch.NameMissingLists(recorded, MockLaunch.Expect(LaunchMode.WithoutSkills)));
        Dictionary<string, string> environment = WriteMockClaude($"cat > '{received}'; cat '{session}'");

        SessionRun run = await new ClaudeSessions(environment).RunAsync(CreateRequest());

        Assert.DoesNotContain(Prompt, Build(CreateRequest()).Arguments);
        Assert.Equal(Prompt, await File.ReadAllTextAsync(received, TestContext.Current.CancellationToken));
        Assert.Equal(0, Assert.IsType<Finished>(run.Process).ExitCode);
        Assert.NotNull(run.Transcript.ResultEvent);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_a_model_id_is_asked_once_and_the_session_is_stopped()
    {
        string calls = Path.Combine(_programs.Path, "calls");
        Dictionary<string, string> environment = WriteMockClaude(
            $"echo called >> '{calls}'; head -n 1 '{RecordedSession}'; sleep 60");
        ModelIdResolver resolver = new ModelIdResolver(environment);
        Stopwatch watch = Stopwatch.StartNew();

        string first = await resolver.ResolveAsync(new ModelChoice("haiku", "low"));
        string second = await resolver.ResolveAsync(new ModelChoice("haiku", "high"));

        Assert.Equal(["claude-haiku-5-5", "claude-haiku-5-5"], [first, second]);
        Assert.True(watch.Elapsed < LongestWait, $"It took {watch.Elapsed}.");
        Assert.Equal("called\n", await File.ReadAllTextAsync(calls, TestContext.Current.CancellationToken));
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_a_model_id_that_is_not_named_stops_with_the_reason()
    {
        ModelIdResolver resolver = new ModelIdResolver(WriteMockClaude("echo 'no such model' >&2; exit 1"));

        InvalidOperationException refusal = await Assert.ThrowsAsync<InvalidOperationException>(
            () => resolver.ResolveAsync(new ModelChoice("claude-unknown", "low")));

        Assert.Contains("no such model", refusal.Message, StringComparison.Ordinal);
    }

    private static string RecordedSession => TranscriptTests.LocateFixture("session.jsonl");

    private static ProcessRequest Build(SessionRequest request, params (string Name, string Value)[] environment) =>
        ClaudeCommand.Build(request, environment.ToDictionary(variable => variable.Name, variable => variable.Value));

    private static string ReadOption(ProcessRequest command, string name) =>
        command.Arguments.SkipWhile(argument => argument != name).ElementAt(1);

    [UnsupportedOSPlatform("windows")]
    private Dictionary<string, string> WriteMockClaude(string script) => MockClaude.Write(_programs.Path, script);

    private SessionRequest CreateRequest() => new SessionRequest(
        Folder: _work.Path,
        TempFolder: TempFolder,
        Model: new ModelChoice("haiku", "high"),
        ExactModel: "claude-haiku-5-5",
        Role: Role.Writer,
        Prompt: Prompt,
        ResumeId: "",
        TurnsLeft: 7,
        TimeLeft: LongestWait,
        ExtraEnvironment: new Dictionary<string, string> { ["GIT_CONFIG_GLOBAL"] = GitSettings },
        SettingsFile: SettingsFile,
        Skills: SkillSet.None);
}
