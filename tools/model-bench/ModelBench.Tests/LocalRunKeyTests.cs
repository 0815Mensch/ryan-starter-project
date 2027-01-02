using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class LocalRunKeyTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    public LocalRunKeyTests()
    {
        MockWriterPrompt.Write(_repository.Files);
        MockReviewPrompt.Write(_repository.Files);
    }

    public static TheoryData<Wrapper> Wrappers => new TheoryData<Wrapper>(Enum.GetValues<Wrapper>());

    public void Dispose() => _repository.Dispose();

    [Theory]
    [InlineData("ModelProxy.cs")]
    [InlineData("ProxyRules.cs")]
    [InlineData("LocalOutcome.cs")]
    [InlineData("OllamaServer.cs")]
    public void Assert_a_changed_proxy_rule_gives_a_new_key_for_local_setups_only(string file) =>
        AssertOnlyLocalKeysChange($".Local.{file}");

    [Theory]
    [InlineData("LocalSessions.cs")]
    [InlineData("IWrapperLaunch.cs")]
    [InlineData("ClaudeCodeLaunch.cs")]
    public void Assert_a_changed_wrapper_file_gives_a_new_key_for_local_setups_only(string file) =>
        AssertOnlyLocalKeysChange($".Sessions.Wrappers.{file}");

    [Theory]
    [InlineData("ModelBench.Sessions.Wrappers.ClaudeCodeLaunch.cs", "gpt-oss:20b~claude", "gpt-oss:20b~codex")]
    [InlineData("ModelBench.Sessions.Wrappers.CodexLaunch.cs", "gpt-oss:20b~codex", "gpt-oss:20b~claude")]
    [InlineData("ModelBench.Sessions.ClaudeCommand.cs", "gpt-oss:20b~claude", "gpt-oss:20b~codex")]
    [InlineData(
        "ModelBench.Sessions.Wrappers.Skills.OpenCodeSkillsLaunch.cs",
        "gpt-oss:20b+skills~opencode",
        "gpt-oss:20b+skills~claude")]
    [InlineData(
        "ModelBench.Sessions.Wrappers.Skills.GooseSkillsLaunch.cs",
        "gpt-oss:20b+skills~goose",
        "gpt-oss:20b+skills~claude")]
    [InlineData(
        "ModelBench.Sessions.Wrappers.Skills.CodexSkillsLaunch.cs",
        "gpt-oss:20b+skills~codex",
        "gpt-oss:20b+skills~opencode")]
    [InlineData(
        "ModelBench.Sessions.Wrappers.Skills.PiSkillsLaunch.cs",
        "gpt-oss:20b+skills~pi",
        "gpt-oss:20b+skills~opencode")]
    [InlineData(
        "ModelBench.Sessions.Wrappers.Skills.QwenSkillsLaunch.cs",
        "gpt-oss:20b+skills~qwen",
        "gpt-oss:20b+skills~claude")]
    public void Assert_a_changed_launch_gives_a_new_key_only_for_its_wrapper(string file, string its, string other)
    {
        RuleSource[] before = [new RuleSource(file, "started")];
        RuleSource[] after = [new RuleSource(file, "changed")];
        RunInputs ofThisWrapper = CreateInputs(its) with { RuleSources = before };
        RunInputs ofAnother = CreateInputs(other) with { RuleSources = before };

        Assert.NotEqual(RunKey.Of(ofThisWrapper), RunKey.Of(ofThisWrapper with { RuleSources = after }));
        Assert.Equal(RunKey.Of(ofAnother), RunKey.Of(ofAnother with { RuleSources = after }));
    }

    [Theory]
    [MemberData(nameof(Wrappers))]
    public void Assert_a_changed_home_copy_changes_the_key_only_of_a_wrapper_that_copies_skills_home(Wrapper wrapper) =>
        Assert.Equal(
            CopiesSkillsHome(wrapper),
            HasNewKeyAfterHomeCopyChange($"gpt-oss:20b+skills~{WrapperNames.NameOf(wrapper)}"));

    [Theory]
    [InlineData("haiku/sonnet+skills")]
    [InlineData("gpt-oss:20b~codex")]
    [InlineData("gpt-oss:20b~pi")]
    [InlineData("gpt-oss:20b~qwen")]
    public void Assert_a_changed_home_copy_keeps_the_key_of_the_other_setups(string other) =>
        Assert.False(HasNewKeyAfterHomeCopyChange(other));

    [Theory]
    [InlineData("ModelBench.Sessions.Wrappers.Skills.SkillsLaunches.cs")]
    [InlineData("ModelBench.Running.SkillCopy.cs")]
    [InlineData("ModelBench.Running.WriterBrief.cs")]
    public void Assert_a_skills_file_changes_only_with_skills_keys(string file)
    {
        RuleSource source = Assert.Single(RuleSource.ReadEmbedded(), entry => entry.Name == file);
        RuleSource[] changed = [source with { Text = source.Text + "changed" }];
        RunInputs bare = CreateInputs("gpt-oss:20b") with { RuleSources = [source] };
        RunInputs skilled = CreateInputs("gpt-oss:20b+skills") with { RuleSources = [source] };

        Assert.Equal(RunKey.Of(bare), RunKey.Of(bare with { RuleSources = changed }));
        Assert.NotEqual(RunKey.Of(skilled), RunKey.Of(skilled with { RuleSources = changed }));
    }

    [Theory]
    [InlineData("ModelBench.Sessions.Wrappers.Subagents.SubagentSupport.cs")]
    [InlineData("ModelBench.Sessions.Wrappers.Subagents.ISubagentSettings.cs")]
    public void Assert_a_subagents_file_changes_only_continuous_keys(string file)
    {
        RuleSource source = Assert.Single(RuleSource.ReadEmbedded(), entry => entry.Name == file);
        RuleSource[] changed = [source with { Text = source.Text + "changed" }];
        RunInputs continuous = CreateInputs("gpt-oss:20b+skills-continuous") with { RuleSources = [source] };
        RunInputs[] others =
        [
            CreateInputs("gpt-oss:20b") with { RuleSources = [source] },
            CreateInputs("gpt-oss:20b+skills") with { RuleSources = [source] },
            CreateInputs("haiku+skills-continuous") with { RuleSources = [source] },
        ];

        Assert.NotEqual(RunKey.Of(continuous), RunKey.Of(continuous with { RuleSources = changed }));
        Assert.All(others, other => Assert.Equal(RunKey.Of(other), RunKey.Of(other with { RuleSources = changed })));
    }

    [Theory]
    [InlineData("ModelBench.Running.HandoffLoop.cs")]
    [InlineData("ModelBench.Running.HandoffPrompts.cs")]
    [InlineData("ModelBench.Running.ReviewPrompts.cs")]
    [InlineData("ModelBench.Sessions.ReplyLine.cs")]
    public void Assert_a_handoff_file_changes_only_the_keys_of_a_handoff(string file)
    {
        RuleSource source = Assert.Single(RuleSource.ReadEmbedded(), entry => entry.Name == file);
        RuleSource[] changed = [source with { Text = source.Text + "changed" }];
        RunInputs handoff = CreateInputs("haiku+skills") with { RuleSources = [source] };
        RunInputs[] others =
        [
            CreateInputs("haiku") with { RuleSources = [source] },
            CreateInputs("haiku+skills-continuous") with { RuleSources = [source] },
        ];

        Assert.NotEqual(RunKey.Of(handoff), RunKey.Of(handoff with { RuleSources = changed }));
        Assert.All(others, other => Assert.Equal(RunKey.Of(other), RunKey.Of(other with { RuleSources = changed })));
    }

    [Fact]
    public void Assert_the_method_is_part_of_the_setup_and_the_key()
    {
        RunInputs handoff = CreateInputs("haiku+skills");
        RunInputs continuous = CreateInputs("haiku+skills-continuous");

        Assert.NotEqual(handoff.Setup, continuous.Setup);
        Assert.NotEqual(handoff.Setup.FolderName, continuous.Setup.FolderName);
        Assert.NotEqual(RunKey.Of(handoff), RunKey.Of(continuous));
    }

    [Theory]
    [InlineData("gpt-oss:20b")]
    [InlineData("haiku/gpt-oss:20b")]
    [InlineData("gpt-oss:20b/haiku")]
    public async Task Assert_another_context_size_of_the_server_gives_a_new_key(string setup) =>
        Assert.NotEqual(
            await CreateKeyAsync(setup, contextSize: 64_000, claudeRelease: 1),
            await CreateKeyAsync(setup, contextSize: 128_000, claudeRelease: 1));

    [Theory]
    [InlineData("gpt-oss:20b")]
    [InlineData("gpt-oss:20b+skills")]
    [InlineData("gpt-oss:20b+skills-continuous")]
    public async Task Assert_a_new_claude_release_keeps_the_key_of_a_local_run(string setup) =>
        Assert.Equal(
            await CreateKeyAsync(setup, contextSize: 64_000, claudeRelease: 1),
            await CreateKeyAsync(setup, contextSize: 64_000, claudeRelease: 2));

    [Theory]
    [InlineData("haiku@low+skills")]
    [InlineData("haiku@low+skills-continuous")]
    [InlineData("haiku/gpt-oss:20b+skills")]
    [InlineData("gpt-oss:20b/haiku+skills")]
    public async Task Assert_a_new_release_of_a_used_claude_model_gives_a_new_key(string setup) =>
        Assert.NotEqual(
            await CreateKeyAsync(setup, contextSize: 64_000, claudeRelease: 1),
            await CreateKeyAsync(setup, contextSize: 64_000, claudeRelease: 2));

    private static bool CopiesSkillsHome(Wrapper wrapper)
    {
        using TemporaryFolder copy = TemporaryFolder.Create("key-copy");
        using TemporaryFolder home = TemporaryFolder.Create("key-home");
        TestFile.Write(Path.Combine(copy.Path, ".claude/skills/some/SKILL.md"), "Some skill.");
        SessionRequest request = MockWrapperSession.CreateRequest() with
        {
            Folder = copy.Path,
            Skills = SkillSet.WithoutSubagents,
            Wrapper = wrapper,
        };

        Assert.IsType<Built>(SkillsLaunches.For(wrapper)).Launch.Prepare(request, home.Path);

        return Directory.Exists(Path.Combine(home.Path, ".agents", "skills"));
    }

    private bool HasNewKeyAfterHomeCopyChange(string setup)
    {
        RuleSource source = Assert.Single(
            RuleSource.ReadEmbedded(),
            entry => entry.Name == "ModelBench.Sessions.Wrappers.Skills.HomeSkills.cs");
        RuleSource changed = source with { Text = source.Text + "changed" };
        RunInputs inputs = CreateInputs(setup) with { RuleSources = [source] };
        return RunKey.Of(inputs) != RunKey.Of(inputs with { RuleSources = [changed] });
    }

    private Task<RunKey> CreateKeyAsync(string setup, int contextSize, int claudeRelease)
    {
        RunKeys keys = new RunKeys(
            _repository.Files,
            model => Task.FromResult(model.IsLocal
                ? new LoadedModel(model.Name, contextSize)
                : new LoadedModel($"{model.Name}-{claudeRelease}", RunInputs.ModelsOwnContext)),
            new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1));
        return keys.CreateAsync(
            _repository.ReadTicket(),
            Setup.Parse(setup),
            BuildPlace.Sandbox,
            SandboxRules.NotUsed);
    }

    private void AssertOnlyLocalKeysChange(string nameEnd)
    {
        IReadOnlyList<RuleSource> sources = RuleSource.ReadEmbedded();
        RuleSource source = Assert.Single(sources, entry => entry.Name.EndsWith(nameEnd, StringComparison.Ordinal));
        RuleSource[] changed = [.. sources.Except([source]), source with { Text = source.Text + "changed" }];
        RunInputs claude = CreateInputs("haiku@low/sonnet@low") with
        {
            RuleSources = [.. sources.Except([source]), source],
        };
        RunInputs localWriter = claude with { Setup = Setup.Parse("gpt-oss:20b/haiku@low") };
        RunInputs localReviewer = claude with { Setup = Setup.Parse("haiku@low/gpt-oss:20b") };

        Assert.Equal(RunKey.Of(claude), RunKey.Of(claude with { RuleSources = changed }));
        Assert.All(
            [localWriter, localReviewer],
            local => Assert.NotEqual(RunKey.Of(local), RunKey.Of(local with { RuleSources = changed })));
    }

    private RunInputs CreateInputs(string setup) =>
        new RunInputs(
            Files: _repository.Files,
            Ticket: _repository.ReadTicket(),
            Setup: Setup.Parse(setup),
            Models: new ModelIds(Writer: "writer-1", Reviewer: "reviewer-1"),
            Limits: new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1),
            Place: BuildPlace.Local,
            ContextTokens: RunInputs.ModelsOwnContext,
            RuleSources: []);
}
