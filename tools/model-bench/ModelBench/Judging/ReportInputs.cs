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
    private const int ReviewsPerCase = 3;

    public IReadOnlyList<RunResult> ReferenceRuns { get; init; } = [];

    public IReadOnlyList<SpecResult> SpecReferenceRuns { get; init; } = [];

    public IReadOnlyList<RunCalls> Holes { get; init; } = [];

    public IReadOnlyList<SpecResult> SpecRuns { get; init; } = [];

    public IReadOnlyDictionary<string, string> CurrentSpecTicketKeys { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    public IReadOnlyList<SpecRunScore> SpecScores { get; init; } = [];

    public IReadOnlyList<ReferenceScore> ReferenceScores { get; init; } = [];

    public IReadOnlyList<ReferenceScore> ApprovedSpecScores { get; init; } = [];

    public int TicketCount { get; init; }

    public CleanChecks Checks { get; init; } = CleanChecks.None;

    public IReadOnlyList<ReviewResult> SpecReviews { get; init; } = [];

    public int SpecReviewsDue { get; init; }

    public bool IsCurrent(RunResult run) =>
        CurrentTicketKeys.TryGetValue(run.Ticket, out string? key) && key == run.Key.Ticket;

    public bool IsCurrent(SpecResult run) =>
        CurrentSpecTicketKeys.TryGetValue(run.Ticket, out string? key) && key == run.Key.Ticket;

    public static ReportInputs Read(RepositoryFiles files, string resultsFolder)
    {
        IReadOnlyList<RunResult> results = new ResultStore(resultsFolder).ReadAll();
        ResultStore references = new ResultStore(Path.Combine(resultsFolder, Reference.StoreFolder));
        IReadOnlyList<RunResult> referenceRuns = references.ReadAll();
        ResultStore specReferences = new ResultStore(Path.Combine(resultsFolder, ReferenceSpec.StoreFolder));
        IReadOnlyList<ReviewResult> reviews = new ReviewStore(resultsFolder).ReadAll();
        HashSet<string> ran = results.Concat(referenceRuns)
            .Select(result => result.Ticket)
            .Concat(reviews.Select(review => review.Ticket))
            .ToHashSet(StringComparer.Ordinal);
        Dictionary<string, string> ticketKeys = CampaignState.HashTickets(
            files,
            [.. Ticket.ReadAll(files.BenchFolder).Where(ticket => ran.Contains(ticket.Name))]);
        return new ReportInputs(
            results,
            ticketKeys,
            new RunScores(files, resultsFolder).Find(results, ticketKeys),
            reviews,
            new MatchStore(resultsFolder).ReadAll(),
            CurrentCases.Read(files, reviews))
        {
            ReferenceRuns = referenceRuns,
            SpecReferenceRuns = specReferences.ReadAllSpecs(),
            Checks = CleanChecks.Read(resultsFolder),
            Holes =
            [
                .. new ResultStore(resultsFolder).Holes.ReadAll(),
                .. ReadHoles(references, Reference.StoreFolder),
                .. ReadHoles(specReferences, ReferenceSpec.StoreFolder),
            ],
        }.AddSpecTest(files, resultsFolder).AddReferenceScores(files, resultsFolder);
    }

    private static int CountSpecReviewsDue(RepositoryFiles files) =>
        Ticket.ReadAll(files.BenchFolder).Sum(ticket => SpecReviewCases.Of(ticket).Count) * ReviewsPerCase;

    private ReportInputs AddSpecReviews(RepositoryFiles files, string resultsFolder)
    {
        IReadOnlyList<ReviewResult> specReviews = ReviewStore.OfSpecReviews(resultsFolder).ReadAll();
        return this with
        {
            SpecReviews = specReviews,
            SpecReviewsDue = specReviews.Count == 0 ? 0 : CountSpecReviewsDue(files),
            CurrentCaseKeys = CurrentCases.Read(files, [.. Reviews, .. specReviews]),
        };
    }

    private ReportInputs AddReferenceScores(RepositoryFiles files, string resultsFolder) => this with
    {
        ReferenceScores = new RunScores(files, resultsFolder).FindReferences(CurrentTicketKeys),
    };

    private ReportInputs AddSpecTest(RepositoryFiles files, string resultsFolder)
    {
        IReadOnlyList<SpecResult> runs = new ResultStore(resultsFolder).ReadAllSpecs();
        Dictionary<string, string> ticketKeys = HashSpecTestTickets(files, runs);
        SpecRunScores scores = new SpecRunScores(files, resultsFolder);
        return AddSpecReviews(files, resultsFolder) with
        {
            SpecRuns = runs,
            CurrentSpecTicketKeys = ticketKeys,
            SpecScores = scores.Find(runs, ticketKeys),
            ApprovedSpecScores = scores.FindApproved(ticketKeys),
            TicketCount = Ticket.ReadAll(files.BenchFolder).Count,
        };
    }

    private static Dictionary<string, string> HashSpecTestTickets(RepositoryFiles files, IEnumerable<SpecResult> runs)
    {
        HashSet<string> ran = runs.Select(run => run.Ticket).ToHashSet(StringComparer.Ordinal);
        return Ticket.ReadAll(files.BenchFolder)
            .Where(ticket => ran.Contains(ticket.Name))
            .ToDictionary(
                ticket => ticket.Name,
                ticket => RunKey.HashSpecTestTicket(files, ticket),
                StringComparer.Ordinal);
    }

    private static IEnumerable<RunCalls> ReadHoles(ResultStore store, string storeFolder) =>
        store.Holes.ReadAll().Select(hole => hole with { Run = $"{storeFolder}/{hole.Run}" });
}
