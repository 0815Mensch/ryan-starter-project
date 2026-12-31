using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Local;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class ReviewTest
{
    internal static readonly IReadOnlyList<SkillSet> SkillSets = [SkillSet.None, SkillSet.Full];

    private static readonly Dictionary<ReviewStanding, string> Notes = new Dictionary<ReviewStanding, string>
    {
        [ReviewStanding.AwaitsJudge] = "Waiting for --judge, then --review-test again",
        [ReviewStanding.FailsNearlyEverything] =
            "Fails nearly everything with skills; --review-test again also reviews it without them",
    };

    private const int Repeats = 3;

    private static readonly ModelChoice NeverAsked = new ModelChoice(Name: "haiku", Level: "low");

    private readonly ReviewBench _bench;

    private readonly ReviewStore _store;

    private readonly ReviewerSessions _reviewer;

    private readonly ReviewLoop _loop;

    private readonly ChainReview _chain;

    private readonly RunKeys _keys;

    private readonly ReviewFallback _fallback;

    public ReviewTest(ReviewBench bench)
    {
        _bench = bench;
        _store = new ReviewStore(bench.ResultsFolder);
        _reviewer = new ReviewerSessions(bench.Sessions);
        RunOptions options = bench.Options with { BuildHost = new CheckReusingBuildHost(bench.Options.BuildHost) };
        RoleSessions sessions = new RoleSessions(_reviewer, bench.LoadModelAsync, options);
        _loop = new ReviewLoop(bench.Files, sessions, options);
        _chain = new ChainReview(bench.Files, sessions, options);
        _keys = new RunKeys(bench.Files, bench.LoadModelAsync, bench.Options.Limits);
        _fallback = new ReviewFallback(bench.Files, bench.ResultsFolder);
    }

    public async Task<ReviewTestResult> RunAsync(IReadOnlyList<ModelChoice> reviewers)
    {
        Wrapper recorded = new StageRecords(_bench.ResultsFolder).ReadWinner();
        List<Round> rounds = [];
        foreach (ModelChoice model in reviewers)
        {
            Setup skilled = new Setup(model, new WithReviewer(model), ReviewMethod.Handoff).Resolve(recorded);
            Round round = await ReviewModelAsync(skilled);
            if (round.Result is ReviewTestResult.Stopped stopped)
            {
                return stopped;
            }

            rounds.Add(round);
        }

        await SayFallbacksAsync(rounds);
        return new ReviewTestResult.Done(
            [.. rounds.Select(round => round.Result).OfType<ReviewTestResult.Done>().SelectMany(done => done.Results)]);
    }

    private BuildPlace Place => _bench.Options.BuildHost.Place;

    private async Task<Round> ReviewModelAsync(Setup skilled)
    {
        Round round = await FinishAllAsync(skilled);
        if (round.Result is not ReviewTestResult.Done done)
        {
            return round;
        }

        ReviewStanding standing = _fallback.Judge(done.Results);
        if (standing != ReviewStanding.FailsNearlyEverything || round.HasNewReview)
        {
            return round with { Standing = standing };
        }

        Round plain = await FinishAllAsync(skilled.WithoutSkills());
        return plain.Result is ReviewTestResult.Done alone
            ? round with { Result = new ReviewTestResult.Done([.. done.Results, .. alone.Results]) }
            : plain;
    }

    private async Task<Round> FinishAllAsync(Setup setup)
    {
        List<ReviewResult> results = [];
        bool hasNewReview = false;
        foreach (PlannedReview planned in Plan(setup))
        {
            ReviewStep step = await FinishAsync(planned);
            if (step is not Kept kept)
            {
                return new Round(setup.Writer, new ReviewTestResult.Stopped(step.Summary));
            }

            results.Add(kept.Result);
            hasNewReview |= !kept.IsReused;
        }

        return new Round(setup.Writer, new ReviewTestResult.Done(results)) { HasNewReview = hasNewReview };
    }

    private async Task SayFallbacksAsync(IReadOnlyList<Round> rounds)
    {
        foreach ((ReviewStanding standing, string note) in Notes)
        {
            string[] models =
                [.. rounds.Where(round => round.Standing == standing).Select(round => round.Model.ToString())];
            if (models.Length > 0)
            {
                await _bench.Output.WriteLineAsync($"{note}: {string.Join(", ", models)}");
            }
        }
    }

    private IEnumerable<PlannedReview> Plan(Setup setup) =>
        from ticket in Ticket.ReadAll(_bench.Files.BenchFolder)
        from reviewCase in ReviewCases.Of(ticket)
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
        RunKey caseKey = RunKey.ForCase(setupKey, planned.Case);

        RunKey key = planned.Setup.UsesSkills
            ? RunKey.ForPrompt(caseKey, ChainReview.WritePrompt(ticketName: "<KEY>"))
            : caseKey;
        string folder = _store.Folder(planned.Slot, Place);
        if (ReviewStore.TryRead(folder, out ReviewResult? finished) && finished.Key == key)
        {
            await _bench.Output.WriteLineAsync("  Not run again, nothing it depends on has changed.");
            return new Kept(finished) { IsReused = true };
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
        string judgedBy = ReviewRules.Read(_bench.Files, planned.Setup);
        ReviewOutcome outcome = planned.Setup.UsesSkills
            ? await _chain.RunAsync(planned.Ticket, planned.Case, planned.Setup, record)
            : await ReviewByBenchPromptAsync(planned, record);
        return outcome switch
        {
            Reviewed reviewed =>
                await StoreAsync(
                    planned, key, record, new Answer(reviewed.Verdict, _reviewer.Reply, FailReason.None, judgedBy)),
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

    private async Task<ReviewOutcome> ReviewByBenchPromptAsync(PlannedReview planned, RunRecord record)
    {
        Workspace copy = CreateCopy(planned, record.CreateFolder("run"));
        ReviewInputs inputs = new ReviewInputs(
            planned.Ticket,
            planned.Setup,
            HoldCopy(copy, record),
            MaxReviews: 1,
            record)
        {
            IsReviewOnly = true,
        };
        return await _loop.RunAsync(inputs);
    }

    private Workspace CreateCopy(PlannedReview planned, TemporaryFolder folder)
    {
        Workspace copy = Workspace.Create(
            _bench.Files,
            planned.Ticket,
            folder,
            planned.Setup.NeededCopy,
            StartSpec.Approved);
        planned.Case.ApplyTo(copy);

        return copy;
    }

    private RoleSession HoldCopy(Workspace copy, RunRecord record) => new RoleSession(
        _reviewer,
        new SessionRequest(
            Folder: copy.Root,
            TempFolder: copy.TempFolder,
            Model: NeverAsked,
            ExactModel: "",
            Role: Role.Writer,
            Prompt: "",
            ResumeId: "",
            TurnsLeft: 0,
            TimeLeft: TimeSpan.Zero,
            ExtraEnvironment: copy.GitEnvironment,
            SettingsFile: "",
            Skills: SkillSet.None),
        new GuardedPlace(copy, new GuardFiles(SettingsFile: "", LogFile: ""), ShellWrapper.None),
        new Budget(_bench.Options.Limits, new Spent()),
        record);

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
            WallTime = record.Elapsed,
            SessionTimes = record.Totals.Times,
            OllamaVersions = record.Totals.OllamaVersions,
            FirstRequest = record.Totals.FirstRequest,
            LaunchSurfaces = record.Totals.LaunchSurfaces,
            Flags = record.Flags,
            JudgedBy = answer.JudgedBy,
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

    private sealed record Answer(ReviewVerdict Verdict, string Text, FailReason Reason, string JudgedBy);

    private abstract record ReviewStep(string Summary);

    private sealed record Kept(ReviewResult Result) : ReviewStep(
        Result.Reason == FailReason.None ? $"Stored: {Result.Verdict}." : $"Stored as failed: {Result.Reason}.")
    {
        public bool IsReused { get; init; }
    }

    private sealed record Round(ModelChoice Model, ReviewTestResult Result)
    {
        public bool HasNewReview { get; init; }

        public ReviewStanding Standing { get; init; } = ReviewStanding.Holds;
    }

    private sealed record Limited(DateTimeOffset ResetsAt) : ReviewStep("Usage limit reached, nothing stored.");

    private sealed record Halted(string Reason) : ReviewStep(Reason);

    private sealed class ReviewerSessions(ISessionRunner runner) : ISessionRunner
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

public sealed record ReviewBench(
    RepositoryFiles Files,
    ISessionRunner Sessions,
    Func<ModelChoice, Task<LoadedModel>> LoadModelAsync,
    RunOptions Options,
    string ResultsFolder,
    TimeProvider Time,
    TextWriter Output);

public abstract record ReviewTestResult
{
    public sealed record Done(IReadOnlyList<ReviewResult> Results) : ReviewTestResult;

    public sealed record Stopped(string Reason) : ReviewTestResult;
}
