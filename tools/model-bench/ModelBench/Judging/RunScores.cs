using ModelBench.Copies;
using ModelBench.Running;

namespace ModelBench.Judging;

public sealed class RunScores(RepositoryFiles files, string resultsFolder)
{
    private readonly ResultStore _results = new ResultStore(resultsFolder);

    private readonly ScoreStore _scores = new ScoreStore(resultsFolder);

    public IReadOnlyList<RunScore> Find(
        IReadOnlyList<RunResult> results,
        IReadOnlyDictionary<string, string> currentTicketKeys)
    {
        if (!_scores.Exists)
        {
            return [];
        }

        Dictionary<string, Ticket> tickets = ReadTicketsWithReference()
            .ToDictionary(ticket => ticket.Name, StringComparer.Ordinal);
        return
        [
            .. results
                .Where(run => run.IsPassed
                    && tickets.ContainsKey(run.Ticket)
                    && currentTicketKeys.GetValueOrDefault(run.Ticket) == run.Key.Ticket)
                .GroupBy(run => run.Ticket, StringComparer.Ordinal)
                .SelectMany(runs => FindOfTicket(
                    ScoringBasis.Read(files, tickets[runs.Key], currentTicketKeys[runs.Key]),
                    runs)),
        ];
    }

    public IReadOnlyList<ReferenceScore> FindReferences(IReadOnlyDictionary<string, string> currentTicketKeys) =>
        _scores.Exists
            ?
            [
                .. ReadTicketsWithReference()
                    .Where(ticket => currentTicketKeys.ContainsKey(ticket.Name) && _scores.HasScores(ticket.Name))
                    .SelectMany(ticket => FindReferenceOfTicket(
                        ScoringBasis.Read(files, ticket, currentTicketKeys[ticket.Name]))),
            ]
            : [];

    private IEnumerable<Ticket> ReadTicketsWithReference() =>
        Ticket.ReadAll(files.BenchFolder).Where(ticket => File.Exists(ticket.ReferenceDiff));

    private IEnumerable<ReferenceScore> FindReferenceOfTicket(ScoringBasis basis) =>
        _scores.TryFind(basis, basis.Reference, out JudgedScore? reference)
            ? [new ReferenceScore(basis.Ticket, reference)]
            : [];

    private IEnumerable<RunScore> FindOfTicket(ScoringBasis basis, IEnumerable<RunResult> runs)
    {
        if (!_scores.TryFind(basis, basis.Reference, out JudgedScore? reference))
        {
            yield break;
        }

        foreach (RunResult run in runs)
        {
            if (_scores.TryFind(basis, CodeChange.Of(_results.ReadChange(run)), out JudgedScore? change)
                && change.JudgeModel == reference.JudgeModel)
            {
                yield return new RunScore(Run: run, Change: change, Reference: reference);
            }
        }
    }
}

public sealed record RunScore(RunResult Run, JudgedScore Change, JudgedScore Reference);
