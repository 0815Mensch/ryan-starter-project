using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public sealed class Judge(
    RepositoryFiles files,
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    JudgeOptions options)
{
    private readonly ResultStore _results = new ResultStore(options.ResultsFolder);

    private readonly ScoreStore _scores = new ScoreStore(options.ResultsFolder);

    public async Task<JudgeResult> RunAsync()
    {
        TicketChanges[] tickets = await ReadTicketsAsync();
        if (tickets.Length == 0)
        {
            return new Judged(Scored: 0, UnreadableGroups: 0);
        }

        return await new JudgeCalls(sessions, options).AskAsync(
            resolveModelAsync,
            bench => tickets.SelectMany(ticket => PlanCalls(ticket, bench)));
    }

    private async Task<TicketChanges[]> ReadTicketsAsync()
    {
        ILookup<string, RunResult> passed = _results.ReadAll()
            .Where(run => run.IsPassed)
            .ToLookup(run => run.Ticket, StringComparer.Ordinal);
        List<TicketChanges> tickets = [];
        foreach (Ticket ticket in Ticket.ReadAll(files.BenchFolder).Where(ticket => passed.Contains(ticket.Name)))
        {
            if (FindMissing(ticket) is string missing)
            {
                await options.Output.WriteLineAsync($"Not scored, the ticket has no {missing}: {ticket.Name}");
                continue;
            }

            ScoringBasis basis = ScoringBasis.Read(files, ticket, RunKey.HashTicket(files, ticket));
            CodeChange[] changes =
            [
                .. passed[ticket.Name]
                    .Where(run => run.Key.Ticket == basis.TicketHash)
                    .Select(run => CodeChange.Of(_results.ReadChange(run)))
                    .DistinctBy(change => change.Hash)
                    .OrderBy(change => change.Hash, StringComparer.Ordinal),
            ];
            if (changes.Length > 0)
            {
                tickets.Add(new TicketChanges(basis, ticket, changes));
            }
        }

        return [.. tickets];
    }

    private static string? FindMissing(Ticket ticket) =>
        (File.Exists(ticket.ReferenceDiff), File.Exists(ticket.SpecFile)) switch
        {
            (false, _) => "reference",
            (_, false) => "approved spec",
            _ => null,
        };

    private IEnumerable<JudgeCall> PlanCalls(TicketChanges ticket, JudgeBench bench)
    {
        CodeChange reference = ticket.Basis.Reference;
        CodeChange[] unscored =
        [
            .. ticket.Changes.Where(change => !IsScored(ticket.Basis, change, bench.ModelId)),
        ];
        CodeChange[] others = [.. unscored.Where(change => change.Hash != reference.Hash)];
        if (unscored.Length == 0)
        {
            return [];
        }

        ShownChange Show(CodeChange change) => ShownChange.Of(files, ticket.Ticket, change);
        return ScoringGroup.Split(Show(reference), [.. others.Select(Show)], options.Random)
            .Select(group => PlanCall(ticket, group));
    }

    private JudgeCall PlanCall(TicketChanges ticket, ScoringGroup<ShownChange> group)
    {
        string prompt = group.WritePrompt(
            opening:
            [
                ticket.Basis.Rubric,
                "# The ticket",
                ticket.Ticket.Text,
                "# The approved spec",
                ticket.Basis.Spec,
            ],
            writeHeading: letter => $"## Change {letter}");
        return JudgeCall.Of(
            ticket.Basis.Ticket,
            prompt,
            group,
            (given, judgement) => Save(ticket.Basis, given, judgement));
    }

    private bool IsScored(ScoringBasis basis, CodeChange change, string model) =>
        _scores.TryFind(basis, change, out Score? score) && score.JudgeModel == model;

    private int Save(ScoringBasis basis, IReadOnlyList<GivenPoints<ShownChange>> given, Judgement judgement)
    {
        GivenPoints<ShownChange>[] unscored =
        [
            .. given.Where(points => !IsScored(basis, points.Member.Change, judgement.ModelId)),
        ];
        foreach (GivenPoints<ShownChange> points in unscored)
        {
            _scores.Save(new Score(
                Ticket: basis.Ticket,
                TicketHash: basis.TicketHash,
                SpecHash: basis.SpecHash,
                DiffHash: points.Member.Change.Hash,
                ReferenceHash: basis.Reference.Hash,
                RubricHash: basis.RubricHash,
                JudgeModel: judgement.ModelId,
                JudgeSession: judgement.Session.SessionId,
                Points: points.Points)
            {
                LaunchSurface = judgement.Session.LaunchSurface,
            });
        }

        return unscored.Length;
    }

    private sealed record TicketChanges(ScoringBasis Basis, Ticket Ticket, IReadOnlyList<CodeChange> Changes);
}

public sealed record JudgeOptions(string ResultsFolder, TimeSpan SessionLimit, Random Random, TextWriter Output);
