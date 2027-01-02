using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public sealed class SpecJudge(
    RepositoryFiles files,
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    JudgeOptions options)
{
    public const string RubricFile = "judge-spec.md";

    private const int HeadingMarkerLength = 8;

    private readonly ResultStore _results = new ResultStore(options.ResultsFolder);

    private readonly ScoreStore _scores = new ScoreStore(options.ResultsFolder);

    public async Task<JudgeResult> RunAfterAsync(JudgeResult codeScores)
    {
        if (codeScores is not Judged code)
        {
            return codeScores;
        }

        JudgeResult result = await RunAsync();
        await options.Output.WriteLineAsync($"Scores of specs stored: {result.Scored}");
        return result is Judged specs
            ? new Judged(code.Scored + specs.Scored, code.UnreadableGroups + specs.UnreadableGroups)
            : result;
    }

    public async Task<JudgeResult> RunAsync()
    {
        TicketSpecs[] tickets = await ReadTicketsAsync();
        if (tickets.Length == 0)
        {
            return new Judged(Scored: 0, UnreadableGroups: 0);
        }

        return await new JudgeCalls(sessions, options).AskAsync(
            resolveModelAsync,
            bench => tickets.SelectMany(ticket => PlanCalls(ticket, bench)));
    }

    private async Task<TicketSpecs[]> ReadTicketsAsync()
    {
        ILookup<string, SpecResult> written = _results.ReadAllSpecs()
            .Where(run => run.Reason == FailReason.None)
            .ToLookup(run => run.Ticket, StringComparer.Ordinal);
        List<TicketSpecs> tickets = [];
        foreach (Ticket ticket in Ticket.ReadAll(files.BenchFolder).Where(ticket => written.Contains(ticket.Name)))
        {
            if (!File.Exists(ticket.SpecFile))
            {
                await options.Output.WriteLineAsync(
                    $"Specs not scored, the ticket has no approved spec: {ticket.Name}");
                continue;
            }

            TicketSpecs found = ReadSpecs(ticket, written[ticket.Name]);
            if (found.Specs.Count > 0)
            {
                tickets.Add(found);
            }
        }

        return [.. tickets];
    }

    private TicketSpecs ReadSpecs(Ticket ticket, IEnumerable<SpecResult> runs)
    {
        SpecScoringBasis basis =
            SpecScoringBasis.Read(files, ticket, RunKey.HashSpecTestTicket(files, ticket));
        ShownSpec[] specs =
        [
            .. runs
                .Where(run => run.Key.Ticket == basis.TicketHash)
                .Select(run => ShownSpec.Of(_results.ReadSpec(run)))
                .DistinctBy(spec => spec.Hash)
                .OrderBy(spec => spec.Hash, StringComparer.Ordinal),
        ];
        return new TicketSpecs(basis, ticket.Text, specs);
    }

    private IEnumerable<JudgeCall> PlanCalls(TicketSpecs ticket, JudgeBench bench)
    {
        ShownSpec approved = ticket.Basis.Approved;
        MissingScores<ShownSpec> CountMissing(ShownSpec spec) => new MissingScores<ShownSpec>(
            spec,
            JudgedScore.CountMissing(_scores.Count(ticket.Basis, spec, bench.ModelId)));
        MissingScores<ShownSpec>[] due =
        [
            .. ticket.Specs
                .Where(spec => spec.Hash != approved.Hash)
                .Select(CountMissing)
                .Where(missing => missing.Count > 0),
        ];
        ILookup<bool, MissingScores<ShownSpec>> isTooLong = due.ToLookup(missing => missing.Member.IsTooLong);
        IEnumerable<JudgeCall> impossible = isTooLong[true]
            .Select(_ => new ImpossibleCall(ticket.Basis.Ticket, ScoredSize.TooLongPrompt));
        return impossible.Concat(ScoringGroup.Plan(CountMissing(approved), [.. isTooLong[false]], options.Random)
            .Select(group => PlanCall(ticket, group)));
    }

    private GroupCall PlanCall(TicketSpecs ticket, ScoringGroup<ShownSpec> group)
    {
        string marker = Guid.NewGuid().ToString("N")[..HeadingMarkerLength];
        return GroupCall.Of(
            ticket.Basis.Ticket,
            ticket.Basis.WritePrompt(ticket.Text, marker, group),
            group,
            (given, judgement) => Save(ticket.Basis, given, judgement));
    }

    private int Save(SpecScoringBasis basis, IReadOnlyList<GivenPoints<ShownSpec>> given, Judgement judgement)
    {
        foreach (GivenPoints<ShownSpec> points in given)
        {
            _scores.Save(new SpecScore(
                Ticket: basis.Ticket,
                TicketHash: basis.TicketHash,
                SpecHash: points.Member.Hash,
                ApprovedSpecHash: basis.Approved.Hash,
                RubricHash: basis.RubricHash,
                FrameHash: SpecScoringBasis.FrameHash,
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

    private sealed record TicketSpecs(SpecScoringBasis Basis, string Text, IReadOnlyList<ShownSpec> Specs);
}
