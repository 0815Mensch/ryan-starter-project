using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public sealed class SpecRunScores(RepositoryFiles files, string resultsFolder)
{
    private readonly ResultStore _results = new ResultStore(resultsFolder);

    private readonly ScoreStore _scores = new ScoreStore(resultsFolder);

    public IReadOnlyList<SpecRunScore> Find(
        IReadOnlyList<SpecResult> runs,
        IReadOnlyDictionary<string, string> currentTicketKeys)
    {
        Dictionary<string, Ticket> tickets = ReadTicketsWithSpec()
            .ToDictionary(ticket => ticket.Name, StringComparer.Ordinal);
        return
        [
            .. runs
                .Where(run => run.Reason == FailReason.None
                    && tickets.ContainsKey(run.Ticket)
                    && currentTicketKeys.GetValueOrDefault(run.Ticket) == run.Key.Ticket)
                .GroupBy(run => run.Ticket, StringComparer.Ordinal)
                .SelectMany(ofTicket => FindOfTicket(
                    SpecScoringBasis.Read(files, tickets[ofTicket.Key], currentTicketKeys[ofTicket.Key]),
                    ofTicket)),
        ];
    }

    public IReadOnlyList<ReferenceScore> FindApproved(IReadOnlyDictionary<string, string> currentTicketKeys) =>
    [
        .. ReadTicketsWithSpec()
            .Where(ticket => currentTicketKeys.ContainsKey(ticket.Name))
            .SelectMany(ticket => FindApprovedOfTicket(
                SpecScoringBasis.Read(files, ticket, currentTicketKeys[ticket.Name]))),
    ];

    private IEnumerable<Ticket> ReadTicketsWithSpec() =>
        Ticket.ReadAll(files.BenchFolder).Where(ticket => File.Exists(ticket.SpecFile));

    private IEnumerable<ReferenceScore> FindApprovedOfTicket(SpecScoringBasis basis) =>
        _scores.TryFind(basis, basis.Approved, out JudgedScore? approved)
            ? [new ReferenceScore(basis.Ticket, approved)]
            : [];

    private IEnumerable<SpecRunScore> FindOfTicket(SpecScoringBasis basis, IEnumerable<SpecResult> runs)
    {
        if (!_scores.TryFind(basis, basis.Approved, out JudgedScore? approved))
        {
            yield break;
        }

        foreach (SpecResult run in runs)
        {
            if (_scores.TryFind(basis, ShownSpec.Of(_results.ReadSpec(run)), out JudgedScore? spec)
                && spec.JudgeModel == approved.JudgeModel)
            {
                yield return new SpecRunScore(run, spec);
            }
        }
    }
}

public sealed record SpecRunScore(SpecResult Run, JudgedScore Spec);
