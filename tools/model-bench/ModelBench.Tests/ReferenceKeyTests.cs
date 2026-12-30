using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ReferenceKeyTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    [Fact]
    public void Assert_a_changed_review_loop_changes_the_key_of_a_run_reviewed_after_its_skills()
    {
        IReadOnlyList<RuleSource> sources = RuleSource.ReadEmbedded();
        RuleSource loop = Assert.Single(
            sources,
            entry => entry.Name.EndsWith(".Running.ReviewLoop.cs", StringComparison.Ordinal));
        RuleSource[] changed = [.. sources.Except([loop]), loop with { Text = loop.Text + "changed" }];
        RunInputs alone = CreateInputs() with { RuleSources = [.. sources.Except([loop]), loop] };
        RunInputs reviewed = alone with { ReviewerAfterSkills = new WithReviewer(ModelChoice.Parse("sonnet@low")) };

        Assert.Equal(RunKey.Of(alone), RunKey.Of(alone with { RuleSources = changed }));
        Assert.NotEqual(RunKey.Of(reviewed), RunKey.Of(reviewed with { RuleSources = changed }));
    }

    public void Dispose() => _repository.Dispose();

    private RunInputs CreateInputs() =>
        new RunInputs(
            Files: _repository.Files,
            Ticket: _repository.ReadTicket(),
            Setup: Setup.Parse("haiku@low+skills-continuous"),
            Models: new ModelIds(Writer: "writer-1", Reviewer: "reviewer-1", Subagents: SubagentIds.None),
            Limits: new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1),
            Place: BuildPlace.Local,
            ContextTokens: RunInputs.ModelsOwnContext,
            RuleSources: []);
}
