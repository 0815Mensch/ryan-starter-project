using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class FirstStage(RepeatedRuns runs, TicketRun run, RepositoryFiles files, string resultsFolder)
{
    public Task<StageReportResult> RunAsync(IReadOnlyList<Wrapper> wrappers, IReadOnlyList<ModelChoice> models) =>
        new StageRuns(runs, run, files, resultsFolder)
            .RunAsync(new StageCall(wrappers, models), StageReport.FileName);
}

public static class ScreenTickets
{
    public static readonly IReadOnlyList<string> Names =
        ["2-1-opening-hours", "3-1-tool-condition", "3-3-loan-limit", "4-1-reservation-queue"];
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
