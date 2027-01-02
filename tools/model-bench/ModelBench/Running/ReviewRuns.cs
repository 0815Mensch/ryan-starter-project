using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

internal sealed class ReviewRuns(ReviewBench bench, ReviewRunSteps steps)
{
    internal const int Repeats = 3;

    private readonly ReviewBench _bench = bench;

    private readonly ReviewRunSteps _steps = steps;

    private readonly RunKeys _keys = new RunKeys(bench.Files, bench.LoadModelAsync, bench.Options.Limits)
    {
        IsOfOneSession = true,
    };

    public IReadOnlyList<Setup> ListSkilledSetups(IReadOnlyList<ModelChoice> reviewers)
    {
        Wrapper recorded = new StageRecords(_bench.ResultsFolder).ReadWinner();
        return
        [
            .. reviewers.Select(model =>
                new Setup(model, new WithReviewer(model), ReviewMethod.Handoff).Resolve(recorded)),
        ];
    }

    public async Task<ReviewsMade> FinishAllAsync(Setup setup)
    {
        List<ReviewResult> results = [];
        bool hasNewReview = false;
        foreach (PlannedReview planned in Plan(setup, _bench.Repeats))
        {
            ReviewStep step = await FinishAsync(planned);
            if (step is not Kept kept)
            {
                return new ReviewsMade(new ReviewTestResult.Stopped(step.Summary));
            }

            results.Add(kept.Result);
            hasNewReview |= !kept.IsReused && Ladder.IsDeciding(planned.Repeat);
        }

        return new ReviewsMade(new ReviewTestResult.Done(results)) { HasNewReview = hasNewReview };
    }

    public async Task<IReadOnlyList<ReviewResult>> ReadDecidingAsync(Setup setup)
    {
        List<ReviewResult> results = [];
        foreach (PlannedReview planned in Plan(setup, Repeats))
        {
            CurrentReview current = await ReadCurrentAsync(planned);
            if (current.Stored is not { } review)
            {
                return [];
            }

            results.Add(review);
        }

        return results;
    }

    private BuildPlace Place => _bench.Options.BuildHost.Place;

    private IEnumerable<PlannedReview> Plan(Setup setup, int repeats) =>
        from ticket in _bench.ListTickets()
        from reviewCase in _steps.CasesOf(ticket)
        from repeat in Enumerable.Range(1, repeats)
        select new PlannedReview(ticket, reviewCase, setup, repeat);

    private async Task<ReviewStep> FinishAsync(PlannedReview planned)
    {
        await _bench.Output.WriteLineAsync(
            $"{planned.Name} on {planned.Ticket.Name} {planned.Case.Name}, repeat {planned.Repeat}");
        CurrentReview current = await ReadCurrentAsync(planned);
        if (current.Stored is { } finished)
        {
            await _bench.Output.WriteLineAsync("  Not run again, nothing it depends on has changed.");
            return new Kept(finished) { IsReused = true };
        }

        RunKey key = current.Key;
        ReviewStep step = await ReviewEmptiedAsync(planned, key);
        while (step is Limited limited)
        {
            await _bench.Output.WriteLineAsync($"  {limited.Summary}");
            await new UsageWait(_bench.Time, _bench.Output).ForAsync(limited.ResetsAt);
            step = await ReviewEmptiedAsync(planned, key);
        }

        await _bench.Output.WriteLineAsync($"  {step.Summary}");
        return step;
    }

    private async Task<CurrentReview> ReadCurrentAsync(PlannedReview planned)
    {
        RunKey setupKey = await _keys.CreateAsync(
            planned.Ticket,
            planned.Setup,
            Place,
            SandboxRules.Of(_bench.Options.BuildHost));
        RunKey key = _steps.CreateKey(setupKey, planned);
        string judgedBy = _steps.ReadJudgedBy(planned.Setup);
        bool isCurrent = ReviewStore.TryRead(_steps.Store.Folder(planned.Slot, Place), out ReviewResult? stored)
            && stored.Key == key
            && stored.JudgedBy == judgedBy;
        return new CurrentReview(key, isCurrent ? stored : null);
    }

    private async Task<ReviewStep> ReviewEmptiedAsync(PlannedReview planned, RunKey key)
    {
        string folder = _steps.Store.Folder(planned.Slot, Place);
        await ResultStore.EmptyRunAsync(folder, _bench.Options.Sandbox);
        RunOrigin origin = await _bench.Options.Origins.StartAsync(planned.Setup);
        using RunRecord record = new RunRecord(folder) { Origin = origin };
        string judgedBy = _steps.ReadJudgedBy(planned.Setup);
        ReviewOutcome outcome = await _steps.ReviewAsync(planned, record);
        return outcome switch
        {
            Reviewed reviewed =>
                await StoreAsync(
                    planned,
                    key,
                    record,
                    new Answer(reviewed.Verdict, _steps.Reviewer.Reply, FailReason.None, judgedBy)),
            Ended { Why: ModelFailed failed } =>
                await StoreAsync(
                    planned, key, record, new Answer(ReviewVerdict.None, Text: "", failed.Reason, judgedBy)),
            Ended { Why: UsageLimited limited } =>
                await KeepTranscriptAsync(folder, record, new Limited(limited.ResetsAt)),
            Ended { Why: GuardHole hole } =>
                await KeepHoleAsync(folder, record, hole),
            Ended { Why: Broken broken } =>
                await KeepTranscriptAsync(folder, record, new Halted(broken.Reason)),
            _ => throw new UnreachableException(),
        };
    }

    private async Task<ReviewStep> StoreAsync(PlannedReview planned, RunKey key, RunRecord record, Answer answer)
    {
        await record.SaveTranscriptsAsync(_steps.Store.Folder(planned.Slot, Place));
        ReviewResult result = new ReviewResult(
            Ticket: planned.Ticket.Name,
            Case: planned.Case.Name,
            Setup: planned.Name,
            Repeat: planned.Repeat,
            Key: key,
            Verdict: answer.Verdict,
            Findings: answer.Text,
            Reason: answer.Reason,
            Usage: record.Totals.Usage,
            ServerRequests: record.Totals.ServerRequests,
            Versions: record.Totals.Versions,
            Place: Place)
        {
            IsOfSpec = _steps.IsOfSpec,
            WallTime = record.Elapsed,
            SessionTimes = record.Totals.Times,
            OllamaVersions = record.Totals.OllamaVersions,
            FirstRequest = record.Totals.FirstRequest,
            LaunchSurfaces = record.Totals.LaunchSurfaces,
            Flags = record.Flags,
            JudgedBy = answer.JudgedBy,
            LocalLoads = record.Totals.LocalLoads,
            Origin = record.Origin,
        };
        _steps.Store.Save(result);
        return new Kept(result);
    }

    private async Task<ReviewStep> KeepHoleAsync(string folder, RunRecord record, GuardHole hole)
    {
        await new HoleStore(_bench.ResultsFolder).SaveAsync(folder, record, hole.Calls);
        return new Halted(hole.Message);
    }

    private static async Task<ReviewStep> KeepTranscriptAsync(string folder, RunRecord record, ReviewStep step)
    {
        await record.SaveLastTranscriptAsync(Path.Combine(folder, "stopped.jsonl"));
        return step;
    }

    private sealed record CurrentReview(RunKey Key, ReviewResult? Stored);

    private sealed record Answer(ReviewVerdict Verdict, string Text, FailReason Reason, string JudgedBy);

    private abstract record ReviewStep(string Summary);

    private sealed record Kept(ReviewResult Result) : ReviewStep(
        Result.Reason == FailReason.None ? $"Stored: {Result.Verdict}." : $"Stored as failed: {Result.Reason}.")
    {
        public bool IsReused { get; init; }
    }

    private sealed record Limited(DateTimeOffset ResetsAt) : ReviewStep("Usage limit reached, nothing stored.");

    private sealed record Halted(string Reason) : ReviewStep(Reason);
}

internal sealed record ReviewRunSteps(
    ReplyKeepingSessions Reviewer,
    ReviewStore Store,
    bool IsOfSpec,
    Func<Ticket, IEnumerable<ReviewCase>> CasesOf,
    Func<RunKey, PlannedReview, RunKey> CreateKey,
    Func<Setup, string> ReadJudgedBy,
    Func<PlannedReview, RunRecord, Task<ReviewOutcome>> ReviewAsync);

internal sealed record PlannedReview(Ticket Ticket, ReviewCase Case, Setup Setup, int Repeat)
{
    public string Name => (Setup with { Reviewer = new NoReviewer() }).FolderName;

    public ReviewSlot Slot => new ReviewSlot(
        Ticket: Ticket.Name,
        Case: Case.Name,
        Setup: Name,
        Repeat: Repeat);
}

internal sealed record ReviewsMade(ReviewTestResult Result)
{
    public bool HasNewReview { get; init; }
}

internal sealed class ReplyKeepingSessions(ISessionRunner runner) : ISessionRunner
{
    public string Reply { get; private set; } = "";

    public async Task<SessionRun> RunAsync(SessionRequest request)
    {
        SessionRun run = await runner.RunAsync(request);
        Reply = run.Outcome is Completed completed ? completed.Text : "";
        return run;
    }
}
