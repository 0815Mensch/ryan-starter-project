using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class RunKeys(
    RepositoryFiles files,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    Limits limits)
{
    public async Task<RunKey> CreateAsync(Ticket ticket, Setup setup, BuildPlace place, SandboxRules sandbox) =>
        RunKey.Of(new RunInputs(
            Files: files,
            Ticket: ticket,
            Setup: setup,
            Models: await ResolveModelsAsync(setup),
            Limits: limits,
            Place: place,
            ContextTokens: RunInputs.ModelsOwnContext,
            RuleSources: RuleSource.ReadEmbedded())
        {
            Sandbox = sandbox,
        });

    private async Task<ModelIds> ResolveModelsAsync(Setup setup) =>
        new ModelIds(
            Writer: await resolveModelAsync(setup.Writer),
            Reviewer: setup.Reviewer is WithReviewer reviewer ? await resolveModelAsync(reviewer.Model) : "",
            Subagents: setup.UsesSkills ? await ResolveSubagentsAsync() : SubagentIds.None);

    private async Task<SubagentIds> ResolveSubagentsAsync() =>
        new SubagentIds(
            Opus: await resolveModelAsync(ModelChoice.Parse("opus")),
            Sonnet: await resolveModelAsync(ModelChoice.Parse("sonnet")),
            Haiku: await resolveModelAsync(ModelChoice.Parse("haiku")));
}
