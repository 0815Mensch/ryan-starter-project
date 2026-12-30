using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class FirstStage(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    public static readonly IReadOnlyList<string> TicketNames =
        ["1-1-due-day-fee", "1-2-search-capitals", "1-3-returned-tool", "3-3-loan-limit"];

    public async Task<StageReportResult> RunAsync(
        IReadOnlyList<Wrapper> wrappers,
        IReadOnlyList<ModelChoice> models)
    {
        StageRuns stageRuns = new StageRuns(runs, run, files, resultsFolder);
        StageReportResult report = await stageRuns.RunAsync(new StageCall(wrappers, models));
        await new StageRecords(resultsFolder).SaveAsync(report);
        return report;
    }
}

public sealed record StageCall(IReadOnlyList<Wrapper> Wrappers, IReadOnlyList<ModelChoice> Models)
{
    public ReviewMethod Method { get; init; } = ReviewMethod.WithoutSkills;

    public bool UsesSkills => Method != ReviewMethod.WithoutSkills;

    public IReadOnlySet<Wrapper> WithoutSubagents { get; init; } = TwoBest.WithoutSubagents;

    public static StageCall WithSkills(Pair best, IReadOnlyList<ModelChoice> models) =>
        new StageCall([best.First, best.Second], models) { Method = ReviewMethod.Handoff };

    public Setup CreateSetup(ModelChoice model, Wrapper wrapper) =>
        new Setup(model, new NoReviewer(), Method) { Wrapper = new Named(wrapper) };

    public IEnumerable<Setup> ListSetups() =>
        Models.SelectMany(model => Wrappers.Select(wrapper => CreateSetup(model, wrapper)));
}
