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

        Dictionary<string, Ticket> tickets = Ticket.ReadAll(files.BenchFolder)
            .Where(ticket => File.Exists(ticket.ReferenceDiff))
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

    private IEnumerable<RunScore> FindOfTicket(ScoringBasis basis, IEnumerable<RunResult> runs)
    {
        if (!_scores.TryFind(basis, basis.Reference, out Score? reference))
        {
            yield break;
        }

        foreach (RunResult run in runs)
        {
            if (_scores.TryFind(basis, CodeChange.Of(_results.ReadChange(run)), out Score? change)
                && change.JudgeModel == reference.JudgeModel)
            {
                yield return new RunScore(Run: run, Change: change, Reference: reference);
            }
        }
    }
}

public sealed record RunScore(RunResult Run, Score Change, Score Reference);
