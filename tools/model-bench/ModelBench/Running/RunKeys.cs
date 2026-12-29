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

    public async Task<RunKey> CreateAsync(Ticket ticket, Setup setup, BuildPlace place, SandboxRules sandbox)
    {
        LoadedModel writer = await loadModelAsync(setup.Writer);
        LoadedModel reviewer =
            setup.Reviewer is WithReviewer named ? await loadModelAsync(named.Model) : NoModel;
        return RunKey.Of(new RunInputs(
            Files: files,
            Ticket: ticket,
            Setup: setup,
            Models: new ModelIds(
                Writer: writer.ExactId,
                Reviewer: reviewer.ExactId,
                Subagents: setup.UsesSkills ? await ResolveSubagentsAsync() : SubagentIds.None),
            Limits: limits,
            Place: place,

            // A model's size is the server's or its own smaller limit, so the largest shows any change of the server's.
            ContextTokens: Math.Max(writer.ContextSize, reviewer.ContextSize),
            RuleSources: RuleSource.ReadEmbedded())
        {
            Sandbox = sandbox,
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
