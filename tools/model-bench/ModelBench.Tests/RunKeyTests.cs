using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class RunKeyTests : IDisposable
{
    private const string Bare = "haiku@low/sonnet@low";

    private const string Skilled = Bare + "+skills";

    private const string BuildRuleFile = "Directory.Build.props";

    private const string SkillFile = ".claude/skills/coding-guidelines/SKILL.md";

    private const string HookFile = ".githooks/pre-push";

    private const string ScriptFile = "tools/wait-job/WaitJob.cs";

    private const string StartedLine = "    public const int Cents = 5;";

    private const string OtherStartedLine = "    public const int Cents = 6;";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly Dictionary<Change, Func<RunInputs, RunInputs>> _changes;

    public RunKeyTests()
    {
        MockWriterPrompt.Write(_repository.Files);
        MockReviewPrompt.Write(_repository.Files);
        MockSkills.WriteBrief(_repository.Files);
        WriteRootFile(HookFile, "exit 0");
        WriteRootFile(ScriptFile, "// waits");
        _changes = ListFileChanges().Concat(ListValueChanges()).ToDictionary();
    }

    public enum Change
    {
        TicketText,
        StartDiff,
        HiddenTest,
        BuildRule,
        Skill,
        GitHook,
        ClaudeFile,
        AgentsFile,
        ToolScript,
        WriterPrompt,
        ReviewPrompt,
        BuildPlace,
        OpusId,
        SonnetId,
        HaikuId,
        WriterId,
        ReviewerId,
        WriterLevel,
        ReviewerLevel,
        GradingRules,
        Turns,
        SessionMinutes,
        BuildMinutes,
        ContextSize,
    }

    public static TheoryData<Change> Changes => new TheoryData<Change>(Enum.GetValues<Change>());

    public void Dispose() => _repository.Dispose();

    [Theory]
    [MemberData(nameof(Changes))]
    public void Assert_each_listed_change_gives_a_new_key(Change change)
    {
        RunInputs inputs = CreateInputs(Skilled);
        RunKey before = RunKey.Of(inputs);

        RunKey after = RunKey.Of(_changes[change](inputs));

        Assert.NotEqual(before, after);
    }

    [Theory]
    [InlineData(Change.Skill)]
    [InlineData(Change.GitHook)]
    [InlineData(Change.ClaudeFile)]
    [InlineData(Change.AgentsFile)]
    [InlineData(Change.ToolScript)]
    [InlineData(Change.OpusId)]
    [InlineData(Change.SonnetId)]
    [InlineData(Change.HaikuId)]
    public void Assert_a_skill_change_keeps_the_key_without_skills(Change change)
    {
        RunInputs inputs = CreateInputs(Bare);
        RunKey before = RunKey.Of(inputs);

        RunKey after = RunKey.Of(_changes[change](inputs));

        Assert.Equal(before, after);
    }

    [Theory]
    [InlineData(Bare, WriterBrief.FileName)]
    [InlineData(Skilled, "writer.md")]
    public void Assert_the_writer_prompt_a_setup_does_not_use_keeps_its_key(string setup, string otherPrompt)
    {
        RunInputs inputs = CreateInputs(setup);
        RunKey before = RunKey.Of(inputs);

        Edit(inputs, Path.Combine(inputs.Files.BenchFolder, otherPrompt));

        Assert.Equal(before, RunKey.Of(inputs));
    }

    [Fact]
    public void Assert_a_sandbox_build_and_a_local_build_have_different_keys()
    {
        RunInputs local = CreateInputs(Bare);
        RunInputs inSandbox = local with { Place = BuildPlace.Sandbox, Sandbox = CreateSandboxRules("oak") };

        Assert.NotEqual(RunKey.Of(local), RunKey.Of(inSandbox));
    }

    [Fact]
    public void Assert_another_build_of_the_template_gives_a_new_key_only_in_the_sandbox()
    {
        RunInputs local = CreateInputs(Bare) with { Sandbox = CreateSandboxRules("oak") };
        RunInputs inSandbox = local with { Place = BuildPlace.Sandbox };

        Assert.Equal(RunKey.Of(local), RunKey.Of(local with { Sandbox = CreateSandboxRules("elm") }));
        Assert.NotEqual(RunKey.Of(inSandbox), RunKey.Of(inSandbox with { Sandbox = CreateSandboxRules("elm") }));
    }

    [Fact]
    public void Assert_changed_network_rules_give_a_new_sandbox_key()
    {
        RunInputs inputs = CreateInputs(Bare) with { Place = BuildPlace.Sandbox, Sandbox = CreateSandboxRules("oak") };
        RunInputs opened = inputs with { Sandbox = inputs.Sandbox with { NetworkRules = "allow all" } };

        Assert.NotEqual(RunKey.Of(inputs), RunKey.Of(opened));
    }

    [Fact]
    public void Assert_a_rebuild_of_the_same_template_keeps_the_key()
    {
        TemplateManifest first = new TemplateManifest(
            Name: "modelbench:first",
            SystemImage: "shell@sha256:oak",
            SdkVersion: "10.0.100",
            Packages: ["xunit.v3/4.0.4"],
            WrapperVersions: new Dictionary<string, string> { ["claude"] = "2.1.0" });
        TemplateManifest rebuilt = first with
        {
            Name = "modelbench:second",
            WrapperVersions = new Dictionary<string, string> { ["claude"] = "2.2.0" },
        };

        Assert.Equal(ComputeKey(first), ComputeKey(rebuilt));
        Assert.NotEqual(ComputeKey(first), ComputeKey(first with { SdkVersion = "10.0.200" }));
    }

    [Fact]
    public void Assert_the_ticket_key_is_the_same_with_and_without_skills()
    {
        RunKey bare = RunKey.Of(CreateInputs(Bare));
        RunKey skilled = RunKey.Of(CreateInputs(Skilled));

        Assert.Equal(bare.Ticket, skilled.Ticket);
        Assert.NotEqual(bare.Shared, skilled.Shared);
    }

    [Fact]
    public void Assert_build_output_in_the_project_keeps_the_key()
    {
        RunInputs inputs = CreateInputs(Bare);
        RunKey before = RunKey.Of(inputs);

        TestFile.Write(Path.Combine(inputs.Files.ProjectFolder, "src/Toolshed/bin/New.dll"), "built");
        TestFile.Write(Path.Combine(inputs.Files.ProjectFolder, "src/Toolshed/obj/New.json"), "built");

        Assert.Equal(before, RunKey.Of(inputs));
    }

    [Fact]
    public void Assert_the_sources_of_the_grading_rules_are_in_the_key()
    {
        IReadOnlyList<RuleSource> sources = RuleSource.ReadEmbedded();

        RuleSource weakening = Assert.Single(
            sources,
            source => source.Name.EndsWith("Weakening.cs", StringComparison.Ordinal));
        Assert.Contains("class Weakening", weakening.Text, StringComparison.Ordinal);
        Assert.Contains(sources, source => source.Name.EndsWith("Grader.cs", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(nameof(ShellRules))]
    [InlineData(nameof(OutsidePaths))]
    public void Assert_changed_shell_or_path_rules_give_a_new_key(string rules)
    {
        IReadOnlyList<RuleSource> sources = RuleSource.ReadEmbedded();
        RuleSource source = Assert.Single(
            sources,
            entry => entry.Name.EndsWith($".{rules}.cs", StringComparison.Ordinal));
        RuleSource changed = source with { Text = source.Text + "// changed" };
        RunInputs inputs = CreateInputs(Bare) with { RuleSources = sources };

        RunKey after = RunKey.Of(inputs with { RuleSources = [.. sources.Except([source]), changed] });

        Assert.Contains($"class {rules}", source.Text, StringComparison.Ordinal);
        Assert.NotEqual(RunKey.Of(inputs), after);
    }

    [Theory]
    [InlineData("BubblewrapCommand.cs")]
    [InlineData("passwd")]
    [InlineData("find-openings.sh")]
    public void Assert_a_changed_bubblewrap_source_gives_a_new_key_only_there(string file)
    {
        IReadOnlyList<RuleSource> sources = RuleSource.ReadEmbedded();
        RuleSource source = Assert.Single(
            sources,
            entry => entry.Name.EndsWith($".Bubblewrap.{file}", StringComparison.Ordinal));
        RuleSource[] changed = [.. sources.Except([source]), source with { Text = source.Text + "changed" }];
        RunInputs local = CreateInputs(Bare) with { RuleSources = [.. sources.Except([source]), source] };
        RunInputs inBubblewrap = local with { Place = BuildPlace.Bubblewrap };

        Assert.Equal(RunKey.Of(local), RunKey.Of(local with { RuleSources = changed }));
        Assert.NotEqual(RunKey.Of(inBubblewrap), RunKey.Of(inBubblewrap with { RuleSources = changed }));
    }

    [Theory]
    [InlineData("ReviewLoop.cs")]
    [InlineData("ReviewPrompts.cs")]
    [InlineData("ReviewVerdicts.cs"), InlineData("ReviewFindings.cs"), InlineData("ReviewLine.cs")]
    public void Assert_a_changed_source_of_the_review_gives_a_new_key_only_with_a_reviewer(string file)
    {
        IReadOnlyList<RuleSource> sources = RuleSource.ReadEmbedded();
        RuleSource source = Assert.Single(
            sources,
            entry => entry.Name.EndsWith($".Running.{file}", StringComparison.Ordinal));
        RuleSource[] changed = [.. sources.Except([source]), source with { Text = source.Text + "changed" }];
        RunInputs reviewed = CreateInputs(Bare) with { RuleSources = [.. sources.Except([source]), source] };
        RunInputs alone = reviewed with { Setup = Setup.Parse("haiku@low") };

        Assert.Equal(RunKey.Of(alone), RunKey.Of(alone with { RuleSources = changed }));
        Assert.NotEqual(RunKey.Of(reviewed), RunKey.Of(reviewed with { RuleSources = changed }));
    }

    [Fact]
    public async Task Assert_the_key_of_a_run_is_built_from_its_limits_and_grading_sources()
    {
        Limits limits = new Limits(Turns: 7, SessionMinutes: 3, BuildMinutes: 2);
        TicketRun run = new TicketRun(
            _repository.Files,
            new MockSessions(_ => MockSessions.ReadFixture("session.jsonl")),
            MockSessions.LoadModelAsync,
            new RunOptions(new ResultStore(_repository.Files.Root), limits, MockBuildHost.Passing));
        RunInputs expected = CreateInputs(Bare) with
        {
            Models = new ModelIds(
                Writer: MockSessions.ExactModel,
                Reviewer: MockSessions.ExactModel,
                Subagents: SubagentIds.None),
            Limits = limits,
            RuleSources = RuleSource.ReadEmbedded(),
        };

        RunKey key = await run.CreateKeyAsync(expected.Ticket, expected.Setup);

        Assert.Equal(RunKey.Of(expected), key);
    }

    private static Dictionary<Change, Func<RunInputs, RunInputs>> ListFileChanges() =>
        new Dictionary<Change, Func<RunInputs, RunInputs>>
        {
            [Change.TicketText] = inputs => Edit(inputs, Path.Combine(inputs.Ticket.Folder, "ticket.md")),
            [Change.StartDiff] = EditStartDiff,
            [Change.HiddenTest] =
                inputs => Edit(inputs, Path.Combine(inputs.Ticket.HiddenFolder, MockRepository.HiddenFile)),
            [Change.BuildRule] = inputs => EditRootFile(inputs, BuildRuleFile),
            [Change.Skill] = inputs => EditRootFile(inputs, SkillFile),
            [Change.GitHook] = inputs => EditRootFile(inputs, HookFile),
            [Change.ClaudeFile] = inputs => EditRootFile(inputs, "CLAUDE.md"),
            [Change.AgentsFile] = inputs => EditRootFile(inputs, "AGENTS.md"),
            [Change.ToolScript] = inputs => EditRootFile(inputs, ScriptFile),
            [Change.WriterPrompt] =
                inputs => Edit(inputs, Path.Combine(inputs.Files.BenchFolder, WriterBrief.FileName)),
            [Change.ReviewPrompt] = inputs => Edit(inputs, Path.Combine(inputs.Files.BenchFolder, "review.md")),
        };

    private static Dictionary<Change, Func<RunInputs, RunInputs>> ListValueChanges() =>
        new Dictionary<Change, Func<RunInputs, RunInputs>>
        {
            [Change.BuildPlace] = inputs => inputs with { Place = BuildPlace.Sandbox },
            [Change.OpusId] = inputs => ChangeSubagents(inputs, ids => ids with { Opus = "opus-2" }),
            [Change.SonnetId] = inputs => ChangeSubagents(inputs, ids => ids with { Sonnet = "sonnet-2" }),
            [Change.HaikuId] = inputs => ChangeSubagents(inputs, ids => ids with { Haiku = "haiku-2" }),
            [Change.WriterId] = inputs => inputs with { Models = inputs.Models with { Writer = "writer-2" } },
            [Change.ReviewerId] = inputs => inputs with { Models = inputs.Models with { Reviewer = "reviewer-2" } },
            [Change.WriterLevel] = inputs => inputs with { Setup = Setup.Parse("haiku@high/sonnet@low+skills") },
            [Change.ReviewerLevel] = inputs => inputs with { Setup = Setup.Parse("haiku@low/sonnet@high+skills") },
            [Change.GradingRules] =
                inputs => inputs with { RuleSources = [new RuleSource(Name: "Grader.cs", Text: "stricter")] },
            [Change.Turns] = inputs => inputs with { Limits = inputs.Limits with { Turns = 21 } },
            [Change.SessionMinutes] = inputs => inputs with { Limits = inputs.Limits with { SessionMinutes = 6 } },
            [Change.BuildMinutes] = inputs => inputs with { Limits = inputs.Limits with { BuildMinutes = 2 } },
            [Change.ContextSize] = inputs => inputs with { ContextTokens = 64_000 },
        };

    private static RunInputs Edit(RunInputs inputs, string file)
    {
        File.AppendAllText(file, "changed\n");
        return inputs;
    }

    private static RunInputs EditRootFile(RunInputs inputs, string file) =>
        Edit(inputs, Path.Combine(inputs.Files.Root, file));

    private static RunInputs EditStartDiff(RunInputs inputs)
    {
        string diff = File.ReadAllText(inputs.Ticket.StartDiff);
        string changed = diff.Replace(StartedLine, OtherStartedLine, StringComparison.Ordinal);
        File.WriteAllText(inputs.Ticket.StartDiff, changed);
        return inputs;
    }

    private static RunInputs ChangeSubagents(RunInputs inputs, Func<SubagentIds, SubagentIds> change) =>
        inputs with { Models = inputs.Models with { Subagents = change(inputs.Models.Subagents) } };

    private RunInputs CreateInputs(string setup) =>
        new RunInputs(
            Files: _repository.Files,
            Ticket: _repository.ReadTicket(),
            Setup: Setup.Parse(setup),
            Models: new ModelIds(
                Writer: "writer-1",
                Reviewer: "reviewer-1",
                Subagents: new SubagentIds(Opus: "opus-1", Sonnet: "sonnet-1", Haiku: "haiku-1")),
            Limits: new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1),
            Place: BuildPlace.Local,
            ContextTokens: RunInputs.ModelsOwnContext,
            RuleSources: [new RuleSource(Name: "Grader.cs", Text: "lenient")]);

    private static SandboxRules CreateSandboxRules(string buildId) =>
        new SandboxRules(TemplateBuildId: buildId, NetworkRules: "deny all");

    private RunKey ComputeKey(TemplateManifest manifest) =>
        RunKey.Of(CreateInputs(Bare) with
        {
            Place = BuildPlace.Sandbox,
            Sandbox = CreateSandboxRules(manifest.ComputeBuildId()),
        });

    private void WriteRootFile(string file, string text) =>
        TestFile.Write(Path.Combine(_repository.Files.Root, file), text);
}
