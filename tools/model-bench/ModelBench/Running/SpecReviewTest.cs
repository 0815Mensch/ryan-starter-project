using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class SpecReviewTest
{
    private const int Repeats = 3;

    private readonly ReviewBench _bench;

    private readonly ReviewStore _store;

    private readonly ReplyKeepingSessions _reviewer;

    private readonly SpecReview _review;

    private readonly RunKeys _keys;

    public SpecReviewTest(ReviewBench bench)
    {
        _bench = bench;
        _store = ReviewStore.OfSpecReviews(bench.ResultsFolder);
        _reviewer = new ReplyKeepingSessions(bench.Sessions);
        _review = new SpecReview(bench.Files, new RoleSessions(_reviewer, bench.LoadModelAsync, bench.Options));
        _keys = new RunKeys(bench.Files, bench.LoadModelAsync, bench.Options.Limits);
    }

    public async Task<ReviewTestResult> RunAsync(IReadOnlyList<ModelChoice> reviewers)
    {
        Wrapper recorded = new StageRecords(_bench.ResultsFolder).ReadWinner();
        List<ReviewResult> results = [];
        foreach (PlannedReview planned in Plan(reviewers, recorded))
        {
            ReviewStep step = await FinishAsync(planned);
            if (step is not Kept kept)
            {
                return new ReviewTestResult.Stopped(step.Summary);
            }

            results.Add(kept.Result);
        }

        return new ReviewTestResult.Done(results);
    }

    private BuildPlace Place => _bench.Options.BuildHost.Place;

    private IEnumerable<PlannedReview> Plan(IReadOnlyList<ModelChoice> reviewers, Wrapper recorded) =>
        from model in reviewers
        let setup = new Setup(model, new WithReviewer(model), ReviewMethod.Handoff).Resolve(recorded)
        from ticket in Ticket.ReadAll(_bench.Files.BenchFolder)
        from reviewCase in SpecReviewCases.Of(ticket)
        from repeat in Enumerable.Range(1, Repeats)
        select new PlannedReview(ticket, reviewCase, setup, repeat);

    private async Task<ReviewStep> FinishAsync(PlannedReview planned)
    {
        await _bench.Output.WriteLineAsync(
            $"{planned.Name} on {planned.Ticket.Name} {planned.Case.Name}, repeat {planned.Repeat}");
        RunKey setupKey = await _keys.CreateAsync(
            planned.Ticket,
            planned.Setup,
            Place,
            SandboxRules.Of(_bench.Options.BuildHost));
        RunKey key = SpecReview.CreateKey(setupKey, planned.Case);
        string folder = _store.Folder(planned.Slot, Place);
        if (ReviewStore.TryRead(folder, out ReviewResult? finished) && finished.Key == key)
        {
            await _bench.Output.WriteLineAsync("  Not run again, nothing it depends on has changed.");
            return new Kept(finished);
        }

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

    private async Task<ReviewStep> ReviewEmptiedAsync(PlannedReview planned, RunKey key)
    {
        string folder = _store.Folder(planned.Slot, Place);
        ResultStore.EmptyRun(folder);
        using RunRecord record = new RunRecord(folder);
        ReviewOutcome outcome = await _review.RunAsync(planned.Ticket, planned.Case, planned.Setup, record);
        return outcome switch
        {
            Reviewed reviewed =>
                await StoreAsync(planned, key, record, new Answer(reviewed.Verdict, _reviewer.Reply, FailReason.None)),
            Ended { Why: ModelFailed failed } =>
                await StoreAsync(planned, key, record, new Answer(ReviewVerdict.None, Text: "", failed.Reason)),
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
        await record.SaveTranscriptsAsync(_store.Folder(planned.Slot, Place));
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
            IsOfSpec = true,
            WallTime = record.Elapsed,
            SessionTimes = record.Totals.Times,
            OllamaVersions = record.Totals.OllamaVersions,
            FirstRequest = record.Totals.FirstRequest,
            LaunchSurfaces = record.Totals.LaunchSurfaces,
            Flags = record.Flags,
        };
        _store.Save(result);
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

    private sealed record PlannedReview(Ticket Ticket, ReviewCase Case, Setup Setup, int Repeat)
    {
        public string Name => (Setup with { Reviewer = new NoReviewer() }).FolderName;

        public ReviewSlot Slot => new ReviewSlot(
            Ticket: Ticket.Name,
            Case: Case.Name,
            Setup: Name,
            Repeat: Repeat);
    }

    private sealed record Answer(ReviewVerdict Verdict, string Text, FailReason Reason);

    private abstract record ReviewStep(string Summary);

    private sealed record Kept(ReviewResult Result) : ReviewStep(
        Result.Reason == FailReason.None ? $"Stored: {Result.Verdict}." : $"Stored as failed: {Result.Reason}.");

    private sealed record Limited(DateTimeOffset ResetsAt) : ReviewStep("Usage limit reached, nothing stored.");

    private sealed record Halted(string Reason) : ReviewStep(Reason);

    private sealed class ReplyKeepingSessions(ISessionRunner runner) : ISessionRunner
    {
        public string Reply { get; private set; } = "";

        public async Task<SessionRun> RunAsync(SessionRequest request)
        {
            SessionRun run = await runner.RunAsync(request);
            Reply = run.Outcome is Completed completed ? completed.Text : "";
            return run;
        }
    }
}
