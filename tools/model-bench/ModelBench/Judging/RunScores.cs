using ModelBench.Copies;
using ModelBench.Running;

namespace ModelBench.Judging;

public static class RunScores
{
    public static IReadOnlyList<RunScore> Find(
        RepositoryFiles files,
        string resultsFolder,
        IReadOnlyList<RunResult> results)
    {
        ScoreStore scores = new ScoreStore(resultsFolder);
        if (!scores.Exists)
        {
            return [];
        }

        ResultStore store = new ResultStore(resultsFolder);
        Dictionary<string, ScoringBasis> bases = Ticket.ReadAll(files.BenchFolder)
            .Where(ticket => File.Exists(ticket.ReferenceDiff))
            .ToDictionary(ticket => ticket.Name, ticket => ScoringBasis.Read(files, ticket), StringComparer.Ordinal);
        List<RunScore> found = [];
        foreach (RunResult run in results.Where(run => run.IsPassed))
        {
            if (bases.TryGetValue(run.Ticket, out ScoringBasis? basis)
                && basis.TicketHash == run.Key.Ticket
                && scores.TryFind(basis, CodeChange.Of(store.ReadChange(run)), out Score? change)
                && scores.TryFind(basis, basis.Reference, out Score? reference))
            {
                found.Add(new RunScore(run, change, reference));
            }
        }

        return [.. found.Where(score => score.Change.JudgeModel == score.Reference.JudgeModel)];
    }
}

public sealed record RunScore(RunResult Run, Score Change, Score Reference);
