using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Running;

namespace ModelBench.Judging;

public sealed record ReportInputs(
    IReadOnlyList<RunResult> Results,
    IReadOnlyDictionary<string, string> CurrentTicketKeys,
    IReadOnlyList<RunScore> Scores,
    IReadOnlyList<ReviewResult> Reviews,
    IReadOnlyList<FindingMatch> Matches,
    CurrentCases CurrentCaseKeys)
{
    public IReadOnlyList<RunResult> ReferenceRuns { get; init; } = [];

    public IReadOnlyList<RunCalls> Holes { get; init; } = [];

    public bool IsCurrent(RunResult run) =>
        CurrentTicketKeys.TryGetValue(run.Ticket, out string? key) && key == run.Key.Ticket;

    public static ReportInputs Read(RepositoryFiles files, string resultsFolder)
    {
        IReadOnlyList<RunResult> results = new ResultStore(resultsFolder).ReadAll();
        ResultStore references = new ResultStore(Path.Combine(resultsFolder, Reference.StoreFolder));
        IReadOnlyList<RunResult> referenceRuns = references.ReadAll();
        HashSet<string> ran =
            results.Concat(referenceRuns).Select(result => result.Ticket).ToHashSet(StringComparer.Ordinal);
        Dictionary<string, string> ticketKeys = Ticket.ReadAll(files.BenchFolder)
            .Where(ticket => ran.Contains(ticket.Name))
            .ToDictionary(ticket => ticket.Name, ticket => RunKey.HashTicket(files, ticket), StringComparer.Ordinal);
        IReadOnlyList<ReviewResult> reviews = new ReviewStore(resultsFolder).ReadAll();
        return new ReportInputs(
            results,
            ticketKeys,
            new RunScores(files, resultsFolder).Find(results, ticketKeys),
            reviews,
            new MatchStore(resultsFolder).ReadAll(),
            CurrentCases.Read(files, reviews))
        {
            ReferenceRuns = referenceRuns,
            Holes =
            [
                .. new ResultStore(resultsFolder).Holes.ReadAll(),
                .. references.Holes.ReadAll()
                    .Select(hole => hole with { Run = $"{Reference.StoreFolder}/{hole.Run}" }),
            ],
        };
    }
}
