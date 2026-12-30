using System.Runtime.CompilerServices;
using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class LaunchSurfaceTests
{
    private const string Added = "sharpen-saw";

    private const string LocalWriter = "gpt-oss:20b";

    private const string NoLists = "Claude Code did not say which tools it started with.";

    private const string WithoutInit =
        """{"type":"result","terminal_reason":"completed","is_error":false,"result":"Mended."}""";

    private const string EnabledTodo = "CLAUDE_CODE_ENABLE_TODO_TOOLS";

    private const string FourTaskTools = "CLAUDE_CODE_ENABLE_TASKS";

    [Theory]
    [InlineData(Role.Writer, SkillSet.None)]
    [InlineData(Role.Writer, SkillSet.WithoutSubagents)]
    [InlineData(Role.Writer, SkillSet.Full)]
    [InlineData(Role.Reviewer, SkillSet.None)]
    [InlineData(Role.Reviewer, SkillSet.Full)]
    public void Assert_every_claude_code_session_with_tools_gets_the_todo_tool(Role role, SkillSet skills)
    {
        SessionRequest request = MockWrapperSession.CreateRequest() with { Role = role, Skills = skills };
        ProcessRequest[] commands =
        [
            ClaudeCommand.Build(request, new Dictionary<string, string>()),
            new ClaudeCodeLaunch().Prepare(request, "/work/home"),
        ];

        Assert.All(commands, command =>
        {
            Assert.Contains("TodoWrite", ReadTools(command));
            Assert.Equal("1", command.Environment[EnabledTodo]);
            Assert.Equal("0", command.Environment[FourTaskTools]);
        });
    }

    [Fact]
    public void Assert_a_judging_session_has_no_tools_and_its_own_list()
    {
        SessionRequest judge = CreateClaudeRequest() with { Role = Role.Judge };
        LaunchSurface expected = LaunchSurface.Expected(LaunchMode.Judging);

        Assert.Equal([""], ReadTools(ClaudeCommand.Build(judge, new Dictionary<string, string>())));
        Assert.Empty(expected.Tools);
        Assert.Equal("", expected.DescribeDifference(judge));
        Assert.Contains(
            "tools +Bash",
            LaunchSurface.Expected(LaunchMode.WithoutSkills).DescribeDifference(judge),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_todo_call_is_neither_refused_nor_flagged()
    {
        using GuardedCopy guarded = new GuardedCopy();
        using TemporaryFolder folder = TemporaryFolder.Create("test-todo");
        GuardFiles files = GuardHook.WriteSettings(folder.Path, guarded.Scope);
        string session = string.Join(
            '\n',
            GuardedCalls.FormatFileCall("toolu_todo", "TodoWrite", "/etc/x"),
            GuardedCalls.FormatResult("toolu_todo", "Todos have been modified."));
        Transcript transcript = Transcript.Read(session);

        string matcher = JsonElement.Parse(File.ReadAllText(files.SettingsFile))
            .GetProperty("hooks").GetProperty("PreToolUse")[0].GetProperty("matcher").ToString();
        Assert.DoesNotContain("TodoWrite", matcher.Split('|'));
        Assert.Single(transcript.ToolCalls);
        Assert.Empty(GuardHook.FindUnguarded(transcript, files.LogFile));
        Assert.Empty(GuardHook.FindOutsideCalls(
            transcript,
            files.LogFile,
            guarded.Scope.WorkFolder,
            ShellWrapper.None).Stopped);
    }

    [Theory]
    [InlineData("tools")]
    [InlineData("MCP servers")]
    [InlineData("slash commands")]
    [InlineData("skills")]
    [InlineData("plugins")]
    [InlineData("agents")]
    public async Task Assert_a_differing_list_stops_and_stores_nothing(string field)
    {
        LaunchSurface claudeLists = AddTo(MockLaunch.Expect(LaunchMode.WithoutSkills), field);
        LaunchSurface localLists = AddTo(MockLaunch.ExpectInSandbox(LaunchMode.WithoutSkills), field);
        using MockReviewedRun claude = new MockReviewedRun { FirstLists = claudeLists };
        await using MockLocalRun local = await MockLocalRun.StartAsync(LocalWriter);
        local.Work = async call =>
        {
            await call.AskModelAsync();
            return MockWrapperCall.EndWith(MockSessions.Finish(MockLaunch.FormatInit(localLists)));
        };

        Stopped[] stopped =
        [
            Assert.IsType<Stopped>(await claude.RunAsync()),
            Assert.IsType<Stopped>(await local.RunAsync()),
        ];

        Assert.All(
            stopped,
            stop => Assert.Contains($"{field} +{Added}.", stop.Reason, StringComparison.Ordinal));
        Assert.False(File.Exists(Path.Combine(claude.RunFolder, ResultFiles.ResultFile)));
        Assert.False(File.Exists(Path.Combine(local.RunFolder, ResultFiles.ResultFile)));
    }

    [Theory]
    [InlineData(SkillSet.None, LaunchMode.WithoutSkills)]
    [InlineData(SkillSet.WithoutSubagents, LaunchMode.Handoff)]
    [InlineData(SkillSet.Full, LaunchMode.Continuous)]
    public void Assert_each_kind_of_session_has_its_own_list(SkillSet skills, LaunchMode mode)
    {
        SessionRequest request = CreateClaudeRequest() with { Skills = skills };

        LaunchMode[] accepted =
        [
            .. Enum.GetValues<LaunchMode>()
                .Where(listed => LaunchSurface.Expected(listed).DescribeDifference(request).Length == 0),
        ];

        Assert.Equal([mode], accepted);
    }

    [Fact]
    public void Assert_a_finished_session_that_names_no_lists_stops()
    {
        SessionRun run = SessionRun.Read(CreateClaudeRequest(), MockSessions.Finish(WithoutInit));

        Assert.Equal(NoLists, Assert.IsType<Broken>(run.Outcome).Reason);
    }

    [Fact]
    public async Task Assert_a_finished_local_session_that_names_no_lists_stops_and_stores_nothing()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.Work = async call =>
        {
            await call.AskModelAsync();
            return MockWrapperCall.EndWith(MockSessions.Finish(WithoutInit));
        };

        Stopped stopped = Assert.IsType<Stopped>(await run.RunAsync());

        Assert.Equal(NoLists, stopped.Reason);
        Assert.False(File.Exists(Path.Combine(run.RunFolder, ResultFiles.ResultFile)));
    }

    [Fact]
    public void Assert_a_missing_tool_is_named()
    {
        LaunchSurface surface = LaunchSurface.Expected(LaunchMode.WithoutSkills);

        string difference = (surface with { Tools = [.. surface.Tools.Where(tool => tool != "TodoWrite")] })
            .DescribeDifference(CreateClaudeRequest());

        Assert.Equal("Claude Code did not start as expected (WithoutSkills): tools -TodoWrite.", difference);
    }

    [Fact]
    public async Task Assert_the_lists_are_stored_with_the_run()
    {
        using MockReviewedRun claude = new MockReviewedRun(MockReviewedRun.FindsNothing);
        await using MockLocalRun local = await MockLocalRun.StartAsync(LocalWriter);

        RunResult ofClaude = await claude.RunToResultAsync();
        RunResult ofLocal = await local.RunToResultAsync();
        await local.RunReviewTestAsync();

        Assert.Equal([Role.Writer, Role.Reviewer], ofClaude.LaunchSurfaces.Select(entry => entry.Role));
        Assert.All(ofClaude.LaunchSurfaces, entry =>
            AssertSameNames(MockLaunch.Expect(LaunchMode.WithoutSkills), entry.Surface));
        AssertSameNames(
            MockLaunch.ExpectInSandbox(LaunchMode.WithoutSkills),
            Assert.Single(ofLocal.LaunchSurfaces).Surface);
        Assert.All(
            new ReviewStore(local.ResultsFolder).ReadAll(),
            review => Assert.Equal(Role.Reviewer, Assert.Single(review.LaunchSurfaces).Role));
        Assert.NotEmpty(new ReviewStore(local.ResultsFolder).ReadAll());
    }

    [Fact]
    public void Assert_the_expected_skills_are_those_of_the_repository()
    {
        string settings = Path.Combine(LocateRepository(), ".claude");
        string[] skills = [.. Directory.GetDirectories(Path.Combine(settings, "skills")).Select(ReadName)];
        string[] agents = [.. Directory.GetFiles(Path.Combine(settings, "agents"), "*.md").Select(ReadName)];

        Assert.All([LaunchMode.Handoff, LaunchMode.Continuous], mode =>
        {
            LaunchSurface expected = LaunchSurface.Expected(mode);
            Assert.Equal(["doctor", "plugin-authoring"], expected.Skills.Except(skills));
            Assert.Empty(skills.Except(expected.Skills));
            Assert.Empty(skills.Except(expected.SlashCommands));
            Assert.Empty(agents.Except(expected.Agents));
        });
    }

    [Theory]
    [InlineData("ClaudeCommand.cs", LocalWriter + "~claude", LocalWriter + "~codex")]
    [InlineData("PassedVariables.cs", "haiku/" + LocalWriter + "~codex", LocalWriter)]
    public void Assert_a_changed_launch_file_gives_a_new_key_for_claude_setups(
        string file,
        string alsoOutdated,
        string stillCurrent)
    {
        using MockRepository repository = MockRepository.Create("\n");
        MockWriterPrompt.Write(repository.Files);
        MockReviewPrompt.Write(repository.Files);
        RuleSource source = Assert.Single(
            RuleSource.ReadEmbedded(),
            entry => entry.Name == $"ModelBench.Sessions.{file}");
        RuleSource changed = source with { Text = source.Text + "changed" };

        bool HasNewKey(string setup)
        {
            RunInputs inputs = CreateInputs(repository, setup) with { RuleSources = [source] };
            return RunKey.Of(inputs) != RunKey.Of(inputs with { RuleSources = [changed] });
        }

        Assert.All(["haiku", "haiku/sonnet", LocalWriter + "/haiku", alsoOutdated], setup =>
            Assert.True(HasNewKey(setup), setup));
        Assert.False(HasNewKey(stillCurrent), stillCurrent);
    }

    private static string[] ReadTools(ProcessRequest command) =>
        command.Arguments.SkipWhile(argument => argument != "--tools").ElementAt(1).Split(',');

    private static SessionRequest CreateClaudeRequest() =>
        MockWrapperSession.CreateRequest() with { Model = new ModelChoice("haiku", "low") };

    private static LaunchSurface AddTo(LaunchSurface surface, string field) => field switch
    {
        "tools" => surface with { Tools = [.. surface.Tools, Added] },
        "MCP servers" => surface with { McpServers = [.. surface.McpServers, Added] },
        "slash commands" => surface with { SlashCommands = [.. surface.SlashCommands, Added] },
        "skills" => surface with { Skills = [.. surface.Skills, Added] },
        "plugins" => surface with { Plugins = [.. surface.Plugins, Added] },
        "agents" => surface with { Agents = [.. surface.Agents, Added] },
        _ => throw new ArgumentException($"No list: {field}", nameof(field)),
    };

    private static void AssertSameNames(LaunchSurface expected, LaunchSurface found)
    {
        Assert.Equal(expected.Tools.Order(StringComparer.Ordinal), found.Tools);
        Assert.Equal(expected.McpServers.Order(StringComparer.Ordinal), found.McpServers);
        Assert.Equal(expected.SlashCommands.Order(StringComparer.Ordinal), found.SlashCommands);
        Assert.Equal(expected.Skills.Order(StringComparer.Ordinal), found.Skills);
        Assert.Equal(expected.Plugins.Order(StringComparer.Ordinal), found.Plugins);
        Assert.Equal(expected.Agents.Order(StringComparer.Ordinal), found.Agents);
    }

    private static string ReadName(string path) => Path.GetFileNameWithoutExtension(path);

    private static string LocateRepository([CallerFilePath] string thisFile = "") =>
        Path.GetFullPath(Path.Combine(thisFile, "..", "..", "..", ".."));

    private static RunInputs CreateInputs(MockRepository repository, string setup) => new RunInputs(
        Files: repository.Files,
        Ticket: repository.ReadTicket(),
        Setup: Setup.Parse(setup),
        Models: new ModelIds(Writer: "writer-1", Reviewer: "reviewer-1", Subagents: SubagentIds.None),
        Limits: new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1),
        Place: BuildPlace.Local,
        ContextTokens: RunInputs.ModelsOwnContext,
        RuleSources: []);
}
