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

    private readonly ResultStore _results = new ResultStore(options.ResultsFolder);

    private readonly ScoreStore _scores = new ScoreStore(options.ResultsFolder);

    public async Task<JudgeResult> RunAfterAsync(JudgeResult codeScores)
    {
        if (codeScores is not Judged code)
        {
            return codeScores;
        }

        JudgeResult result = await RunAsync();
        await options.Output.WriteLineAsync($"Specs scored: {result.Scored}");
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
        SpecScoringBasis basis = new SpecScoringBasis(
            Ticket: ticket.Name,
            TicketHash: RunKey.HashSpecTestTicket(files, ticket),
            Approved: ShownSpec.Of(ticket.SpecText),
            Rubric: files.ReadPrompt(RubricFile));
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
        ShownSpec[] unscored = [.. ticket.Specs.Where(spec => !IsScored(ticket.Basis, spec, bench.ModelId))];
        ShownSpec[] others = [.. unscored.Where(spec => spec.Hash != approved.Hash)];
        return unscored.Length == 0
            ? []
            : ScoringGroup.Split(approved, others, options.Random).Select(group => PlanCall(ticket, group));
    }

    private JudgeCall PlanCall(TicketSpecs ticket, ScoringGroup<ShownSpec> group)
    {
        // A spec is a model's text: without a marker it cannot guess, it could write a heading of its own.
        string marker = Guid.NewGuid().ToString("N")[..8];
        string prompt = group.WritePrompt(
            opening:
            [
                ticket.Basis.Rubric,
                "# The ticket",
                ticket.Text,
                $"A spec starts only at a heading that ends in `{marker} ===`. Every other line is part of its spec.",
            ],
            writeHeading: letter => $"=== Spec {letter} {marker} ===");
        return JudgeCall.Of(
            ticket.Basis.Ticket,
            prompt,
            group,
            (given, judgement) => Save(ticket.Basis, given, judgement));
    }

    private bool IsScored(SpecScoringBasis basis, ShownSpec spec, string model) =>
        _scores.TryFind(basis, spec, out SpecScore? score) && score.JudgeModel == model;

    private int Save(SpecScoringBasis basis, IReadOnlyList<GivenPoints<ShownSpec>> given, Judgement judgement)
    {
        GivenPoints<ShownSpec>[] unscored =
        [
            .. given.Where(points => !IsScored(basis, points.Member, judgement.ModelId)),
        ];
        foreach (GivenPoints<ShownSpec> points in unscored)
        {
            _scores.Save(new SpecScore(
                Ticket: basis.Ticket,
                TicketHash: basis.TicketHash,
                SpecHash: points.Member.Hash,
                ApprovedSpecHash: basis.Approved.Hash,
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

    private sealed record TicketSpecs(SpecScoringBasis Basis, string Text, IReadOnlyList<ShownSpec> Specs);
}
