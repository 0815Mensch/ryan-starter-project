using System.Globalization;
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
    private static readonly ModelChoice Model = new ModelChoice(Name: "fable", Level: "high");

    private readonly ResultStore _results = new ResultStore(options.ResultsFolder);

    private readonly ScoreStore _scores = new ScoreStore(options.ResultsFolder);

    public async Task<JudgeResult> RunAsync()
    {
        TicketChanges[] tickets = await ReadTicketsAsync();
        if (tickets.Length == 0)
        {
            return new Judged(Scored: 0, UnreadableGroups: 0);
        }

        using TemporaryFolder folder = TemporaryFolder.Create("judge");
        Bench bench = new Bench(ModelId: await resolveModelAsync(Model), Folder: folder.Path);
        return await ScoreAsync(tickets.SelectMany(ticket => PlanCalls(ticket, bench)), bench);
    }

    private async Task<JudgeResult> ScoreAsync(IEnumerable<JudgeCall> calls, Bench bench)
    {
        int scored = 0;
        int unreadable = 0;
        foreach (JudgeCall call in calls)
        {
            SessionRun run = await sessions.RunAsync(CreateRequest(call, bench));
            SessionOutcome outcome = SessionOutcome.Of(run);
            if (outcome is not Completed completed)
            {
                await options.Output.WriteLineAsync($"Stopped: {Describe(outcome)}");
                return new JudgeStopped(Describe(outcome), scored);
            }

            Judgement judgement = new Judgement(ModelId: bench.ModelId, SessionId: run.Transcript.SessionId);
            if (call.Group.TryReadAnswer(completed.Text, out IReadOnlyList<GivenPoints> given))
            {
                scored += await SaveAsync(call.Ticket.Basis, given, judgement);
            }
            else
            {
                unreadable++;
                await SayNothingStoredAsync(call.Ticket.Basis);
            }
        }

        return new Judged(Scored: scored, UnreadableGroups: unreadable);
    }

    private static string Describe(SessionOutcome outcome) => outcome switch
    {
        UsageLimited limited when limited.ResetsAt == UsageLimited.UnknownReset =>
            "Usage limit. Give the same command again later.",
        UsageLimited limited => string.Create(
            CultureInfo.InvariantCulture,
            $"Usage limit until {limited.ResetsAt:u}. Give the same command again then."),
        ModelFailed failed => $"The judge's session failed: {failed.Reason}.",
        Broken broken => broken.Reason,
        _ => throw new InvalidOperationException($"Not an end of a judge's session: {outcome}"),
    };

    private SessionRequest CreateRequest(JudgeCall call, Bench bench) => new SessionRequest(
        Folder: bench.Folder,
        TempFolder: bench.Folder,
        Model: Model,
        ExactModel: bench.ModelId,
        Role: Role.Judge,
        Prompt: call.Group.WritePrompt(rubric: call.Ticket.Basis.Rubric, ticketText: call.Ticket.Text),
        ResumeId: "",
        TurnsLeft: 1,
        TimeLeft: options.SessionLimit,
        ExtraEnvironment: new Dictionary<string, string>(StringComparer.Ordinal),
        SettingsFile: "",
        Skills: SkillSet.None);

    private async Task<TicketChanges[]> ReadTicketsAsync()
    {
        ILookup<string, RunResult> passed = _results.ReadAll()
            .Where(run => run.IsPassed)
            .ToLookup(run => run.Ticket, StringComparer.Ordinal);
        List<TicketChanges> tickets = [];
        foreach (Ticket ticket in Ticket.ReadAll(files.BenchFolder).Where(ticket => passed.Contains(ticket.Name)))
        {
            if (!File.Exists(ticket.ReferenceDiff))
            {
                await options.Output.WriteLineAsync($"Not scored, the ticket has no reference: {ticket.Name}");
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
                tickets.Add(new TicketChanges(basis, ticket.Text, changes));
            }
        }

        return [.. tickets];
    }

    private IEnumerable<JudgeCall> PlanCalls(TicketChanges ticket, Bench bench)
    {
        CodeChange reference = ticket.Basis.Reference;
        CodeChange[] unscored =
        [
            .. ticket.Changes.Where(change => !IsScored(ticket.Basis, change, bench.ModelId)),
        ];
        CodeChange[] others = [.. unscored.Where(change => change.Hash != reference.Hash)];
        return unscored.Length == 0
            ? []
            : ScoringGroup.Split(reference, others, options.Random)
                .Select(group => new JudgeCall(ticket, group));
    }

    private bool IsScored(ScoringBasis basis, CodeChange change, string model) =>
        _scores.TryFind(basis, change, out Score? score) && score.JudgeModel == model;

    private Task SayNothingStoredAsync(ScoringBasis basis) =>
        options.Output.WriteLineAsync(
            $"Nothing stored, the judge's answer does not score every change once: {basis.Ticket}");

    private async Task<int> SaveAsync(ScoringBasis basis, IReadOnlyList<GivenPoints> given, Judgement judgement)
    {
        GivenPoints[] unscored = [.. given.Where(points => !IsScored(basis, points.Change, judgement.ModelId))];
        foreach (GivenPoints points in unscored)
        {
            _scores.Save(new Score(
                Ticket: basis.Ticket,
                TicketHash: basis.TicketHash,
                DiffHash: points.Change.Hash,
                ReferenceHash: basis.Reference.Hash,
                RubricHash: basis.RubricHash,
                JudgeModel: judgement.ModelId,
                JudgeSession: judgement.SessionId,
                Points: points.Points));
        }

        await options.Output.WriteLineAsync($"Scored of {basis.Ticket}: {unscored.Length}");
        return unscored.Length;
    }

    private sealed record TicketChanges(ScoringBasis Basis, string Text, IReadOnlyList<CodeChange> Changes);

    private sealed record JudgeCall(TicketChanges Ticket, ScoringGroup Group);

    private sealed record Bench(string ModelId, string Folder);

    private sealed record Judgement(string ModelId, string SessionId);
}

public sealed record JudgeOptions(string ResultsFolder, TimeSpan SessionLimit, Random Random, TextWriter Output);
