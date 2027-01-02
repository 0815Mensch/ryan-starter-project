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
        MissingScores<CodeChange> CountMissing(CodeChange change) => new MissingScores<CodeChange>(
            change,
            JudgedScore.CountMissing(_scores.Count(ticket.Basis, change, bench.ModelId)));
        MissingScores<CodeChange> missingOfReference = CountMissing(reference);
        MissingScores<CodeChange>[] due =
        [
            .. ticket.Changes
                .Where(change => change.Hash != reference.Hash)
                .Select(CountMissing)
                .Where(missing => missing.Count > 0),
        ];
        if (due.Length == 0 && missingOfReference.Count == 0)
        {
            return [];
        }

        return PlanCalls(ticket, missingOfReference, due);
    }

    private IEnumerable<JudgeCall> PlanCalls(
        TicketChanges ticket,
        MissingScores<CodeChange> reference,
        IReadOnlyList<MissingScores<CodeChange>> due)
    {
        MissingScores<ShownChange> shownReference = Show(ticket.Ticket, reference);
        List<MissingScores<ShownChange>> shown = [];
        List<JudgeCall> impossible = [];
        foreach (MissingScores<CodeChange> missing in due)
        {
            try
            {
                shown.Add(Show(ticket.Ticket, missing));
            }
            catch (InvalidOperationException exception)
            {
                string why = $"a change cannot be shown to the judge ({exception.Message})";
                impossible.Add(new ImpossibleCall(ticket.Ticket.Name, why));
            }
        }

        return impossible.Concat(ScoringGroup.Plan(shownReference, shown, options.Random)
            .Select(group => PlanCall(ticket, group)));
    }

    private MissingScores<ShownChange> Show(Ticket ticket, MissingScores<CodeChange> missing) =>
        new MissingScores<ShownChange>(ShownChange.Of(files, ticket, missing.Member), missing.Count);

    private GroupCall PlanCall(TicketChanges ticket, ScoringGroup<ShownChange> group)
    {
        return GroupCall.Of(
            ticket.Basis.Ticket,
            ticket.Basis.WritePrompt(ticket.Ticket.Text, PromptFrame.CreateMarker(), group),
            group,
            (given, judgement) => Save(ticket.Basis, given, judgement));
    }

    private int Save(ScoringBasis basis, IReadOnlyList<GivenPoints<ShownChange>> given, Judgement judgement)
    {
        foreach (GivenPoints<ShownChange> points in given)
        {
            _scores.Save(new Score(
                Ticket: basis.Ticket,
                TicketHash: basis.TicketHash,
                SpecHash: basis.SpecHash,
                DiffHash: points.Member.Change.Hash,
                ReferenceHash: basis.Reference.Hash,
                RubricHash: basis.RubricHash,
                FrameHash: ScoringBasis.FrameHash,
                JudgeModel: judgement.ModelId,
                JudgeEffort: JudgeSession.Effort,
                JudgeSession: judgement.Session.SessionId,
                Points: points.Points)
            {
                Reason = points.Reason,
                LaunchSurface = judgement.Session.LaunchSurface,
            });
        }

        return given.Count;
    }

    private sealed record TicketChanges(ScoringBasis Basis, Ticket Ticket, IReadOnlyList<CodeChange> Changes);
}

public sealed record JudgeOptions(string ResultsFolder, TimeSpan SessionLimit, Random Random, TextWriter Output);
