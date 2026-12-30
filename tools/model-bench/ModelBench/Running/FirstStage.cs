using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class FirstStage(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    public static readonly IReadOnlyList<string> TicketNames =
        ["1-1-due-day-fee", "1-2-search-capitals", "1-3-returned-tool", "3-3-loan-limit"];

    public Task<StageReportResult> RunAsync(IReadOnlyList<Wrapper> wrappers, IReadOnlyList<ModelChoice> models) =>
        new StageRuns(runs, run, files, resultsFolder)
            .RunAsync(new StageCall(wrappers, models), StageReport.FileName);
}

public sealed record StageCall(IReadOnlyList<Wrapper> Wrappers, IReadOnlyList<ModelChoice> Models)
{
    public ReviewMethod Method { get; init; } = ReviewMethod.WithoutSkills;

    public bool UsesSkills => Method != ReviewMethod.WithoutSkills;

    public static Setup CreateSetup(ModelChoice model, Wrapper wrapper, ReviewMethod method) =>
        new Setup(model, new NoReviewer(), method) { Wrapper = new Named(wrapper) };

    public Setup CreateSetup(ModelChoice model, Wrapper wrapper) => CreateSetup(model, wrapper, Method);

    public IEnumerable<Setup> ListSetups() =>
        Models.SelectMany(model => Wrappers.Select(wrapper => CreateSetup(model, wrapper)));
}
