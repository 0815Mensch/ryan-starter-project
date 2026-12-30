using System.Diagnostics;
using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Local;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class ReviewTest
{
    private const int Repeats = 3;

    private static readonly ModelChoice NeverAsked = new ModelChoice(Name: "haiku", Level: "low");

    private readonly ReviewBench _bench;

    private readonly ReviewStore _store;

    private readonly ReviewerSessions _reviewer;

    private readonly ReviewLoop _loop;

    private readonly RunKeys _keys;

    public ReviewTest(ReviewBench bench)
    {
        _bench = bench;
        _store = new ReviewStore(bench.ResultsFolder);
        _reviewer = new ReviewerSessions(bench.Sessions);
        RoleSessions sessions = new RoleSessions(_reviewer, bench.LoadModelAsync, bench.Options);
        _loop = new ReviewLoop(bench.Files, sessions, bench.Options);
        _keys = new RunKeys(bench.Files, bench.LoadModelAsync, bench.Options.Limits);
    }

    public async Task<ReviewTestResult> RunAsync(IReadOnlyList<ModelChoice> reviewers)
    {
        if (Place == BuildPlace.Bubblewrap)
        {
            await _bench.Output.WriteLineAsync("Reviews with skills are not run with --builds bwrap.");
        }

        List<ReviewResult> results = [];
        foreach (PlannedReview planned in Plan(reviewers))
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

    private IEnumerable<PlannedReview> Plan(IReadOnlyList<ModelChoice> reviewers)
    {
        Winners winners = new StageRecords(_bench.ResultsFolder).ReadWinners();
        IReadOnlyList<Ticket> tickets = Ticket.ReadAll(_bench.Files.BenchFolder);
        return
            from model in reviewers
            from setup in ListSetups(model)
            from ticket in tickets
            from reviewCase in ReviewCases.Of(ticket)
            from repeat in Enumerable.Range(1, Repeats)
            select new PlannedReview(ticket, reviewCase, setup.Resolve(winners), repeat);
    }

    private Setup[] ListSetups(ModelChoice model)
    {
        Setup without = new Setup(model, new WithReviewer(model), ReviewMethod.WithoutSkills);
        return Place == BuildPlace.Bubblewrap ? [without] : [without, without with { Method = ReviewMethod.Handoff }];
    }

    private async Task<ReviewStep> FinishAsync(PlannedReview planned)
    {
        await _bench.Output.WriteLineAsync(
            $"{planned.Name} on {planned.Ticket.Name} {planned.Case.Name}, repeat {planned.Repeat}");
        RunKey setupKey = await _keys.CreateAsync(
            planned.Ticket,
            planned.Setup,
            Place,
            SandboxRules.Of(_bench.Options.BuildHost));
        RunKey key = RunKey.ForCase(setupKey, planned.Case);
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
        Workspace copy = CreateCopy(planned, record.CreateFolder("run"));
        ReviewInputs inputs = new ReviewInputs(
            planned.Ticket,
            planned.Setup,
            HoldCopy(copy, record),
            MaxReviews: 1,
            record);
        ReviewOutcome outcome = await _loop.RunAsync(inputs);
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

    private Workspace CreateCopy(PlannedReview planned, TemporaryFolder folder)
    {
        Workspace copy = Workspace.Create(_bench.Files, planned.Ticket, folder, planned.Setup.NeededCopy);
        foreach (string diff in planned.Case.Diffs)
        {
            copy.Apply(diff);
        }

        if (copy.HasSkills)
        {
            CommitCase(copy);
        }

        return copy;
    }

    private static void CommitCase(Workspace copy)
    {
        SkillCopy.Commit(copy, message: "The change to review");
        Git.Run(
            copy.WorkFolder,
            copy.GitEnvironment,
            $"--git-dir={copy.OriginFolder}",
            "fetch",
            "--quiet",
            copy.Root,
            "+refs/heads/*:refs/heads/*");
        Git.Run(copy.Root, copy.GitEnvironment, "fetch", "--quiet", "origin");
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
        };
        _store.Save(result);
        return new Kept(result);
    }

    private async Task<ReviewStep> KeepHoleAsync(string folder, RunRecord record, GuardHole hole)
    {
        await new HoleStore(_bench.ResultsFolder).SaveAsync(folder, record, hole.Calls);
        return new Halted($"Nothing stored, a hole in the guard let through: {string.Join(", ", hole.Calls)}");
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

    private sealed class ReviewerSessions(ISessionRunner runner) : ISessionRunner
    {
        public string Reply { get; private set; } = "";

        public async Task<SessionRun> RunAsync(SessionRequest request)
        {
            if (request.Skills != SkillSet.None)
            {
                Git.Run(request.Folder, request.ExtraEnvironment, "reset", "--quiet", "origin/main");
            }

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

public sealed record ReviewCall(IReadOnlyList<ModelChoice> Reviewers, IReadOnlyList<string> Options)
{
    public const string Option = "--review-test";

    public static ReviewCall Read(IReadOnlyList<string> arguments)
    {
        List<ModelChoice> reviewers = [];
        List<string> options = [];
        Queue<string> left = new Queue<string>(arguments);
        while (left.TryDequeue(out string? name))
        {
            if (name != Option && !SharedOptions.All.Contains(name))
            {
                throw new FormatException(
                    $"{Option} takes no {name}: it reviews every case of every ticket with each model named.");
            }

            string value = ReadValue(name, left);
            if (name == Option)
            {
                reviewers.AddRange(value.Split(',').Select(ModelChoice.Parse));
            }
            else
            {
                options.AddRange([name, value]);
            }
        }

        return new ReviewCall([.. reviewers.Distinct()], options);
    }

    public static string ReadValue(string name, Queue<string> left) =>
        left.TryDequeue(out string? value) ? value : throw new FormatException($"{name} needs a value.");

    public void ThrowIfNotPossibleIn(BuildPlace place)
    {
        string? refusal = Reviewers
            .Select(model => new Setup(model, new WithReviewer(model), ReviewMethod.WithoutSkills).RefusePlace(place))
            .FirstOrDefault(refusal => refusal.Length > 0);
        if (refusal is not null)
        {
            throw new FormatException(refusal);
        }
    }
}
