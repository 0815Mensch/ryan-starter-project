using ModelBench.Running;
using ModelBench.Sessions;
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

    public void Dispose() => _repository.Dispose();

    [Theory]
    [InlineData("ModelProxy.cs")]
    [InlineData("ProxyRules.cs")]
    [InlineData("LocalOutcome.cs")]
    [InlineData("OllamaServer.cs")]
    public void Assert_a_changed_proxy_rule_gives_a_new_key_for_local_setups_only(string file) =>
        AssertOnlyLocalKeysChange($".Local.{file}");

    [Fact]
    public void Assert_a_changed_claude_command_gives_a_new_key_for_local_setups_only() =>
        AssertOnlyLocalKeysChange(".Sessions.ClaudeCommand.cs");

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
            Models: new ModelIds(Writer: "writer-1", Reviewer: "reviewer-1", Subagents: SubagentIds.None),
            Limits: new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1),
            Place: BuildPlace.Local,
            ContextTokens: RunInputs.ModelsOwnContext,
            RuleSources: []);
}
