using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class RunKeys(
    RepositoryFiles files,
    Func<ModelChoice, Task<LoadedModel>> loadModelAsync,
    Limits limits)
{
    private static readonly LoadedModel NoModel =
        new LoadedModel(ExactId: "", ContextSize: RunInputs.ModelsOwnContext);

    public ReviewerChoice ReviewerAfterSkills { get; init; } = new NoReviewer();

    public bool IsSpecTest { get; init; }

    public async Task<RunKey> CreateAsync(Ticket ticket, Setup setup, BuildPlace place, SandboxRules sandbox)
    {
        LoadedModel writer = await loadModelAsync(setup.Writer);
        ReviewerChoice chosen = setup.Reviewer is WithReviewer ? setup.Reviewer : ReviewerAfterSkills;
        LoadedModel reviewer = chosen is WithReviewer named ? await loadModelAsync(named.Model) : NoModel;
        int largestContextSize = Math.Max(writer.ContextSize, reviewer.ContextSize);
        return RunKey.Of(new RunInputs(
            Files: files,
            Ticket: ticket,
            Setup: setup,
            Models: new ModelIds(
                Writer: writer.ExactId,
                Reviewer: reviewer.ExactId,
                Subagents: setup.UsesSkills ? await ResolveSubagentsAsync() : SubagentIds.None),
            Limits: setup.UsesSkills ? limits.ForSkills() : limits,
            Place: place,
            ContextTokens: largestContextSize,
            RuleSources: RuleSource.ReadEmbedded())
        {
            Sandbox = sandbox,
            ReviewerAfterSkills = ReviewerAfterSkills,
            IsSpecTest = IsSpecTest,
        });
    }

    private async Task<SubagentIds> ResolveSubagentsAsync() =>
        new SubagentIds(
            Opus: await ResolveAsync("opus"),
            Sonnet: await ResolveAsync("sonnet"),
            Haiku: await ResolveAsync("haiku"));

    private async Task<string> ResolveAsync(string name) =>
        (await loadModelAsync(ModelChoice.Parse(name))).ExactId;
}
