using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Local;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class ReviewTest
{
    internal static readonly IReadOnlyList<SkillSet> SkillSets = [SkillSet.None, SkillSet.WithoutSubagents];

    private static readonly Dictionary<ReviewStanding, string> Notes = new Dictionary<ReviewStanding, string>
    {
        [ReviewStanding.AwaitsJudge] = "Waiting for --judge, then --review-test again",
        [ReviewStanding.FailsNearlyEverything] =
            "Fails nearly everything with skills; --review-test again also reviews it without them",
    };

    private static readonly ModelChoice NeverAsked = new ModelChoice(Name: "haiku", Level: "low");

    private readonly ReviewBench _bench;

    private readonly ReplyKeepingSessions _reviewer;

    private readonly ReviewLoop _loop;

    private readonly ChainReview _chain;

    private readonly ReviewRuns _runs;

    private readonly ReviewFallback _fallback;

    public ReviewTest(ReviewBench bench)
    {
        _bench = bench;
        _reviewer = new ReplyKeepingSessions(bench.Sessions);
        RunOptions options = bench.Options with { BuildHost = new CheckReusingBuildHost(bench.Options.BuildHost) };
        RoleSessions sessions = new RoleSessions(_reviewer, bench.LoadModelAsync, options);
        _loop = new ReviewLoop(bench.Files, sessions, options);
        _chain = new ChainReview(bench.Files, sessions, options);
        _runs = new ReviewRuns(bench, new ReviewRunSteps(
            Reviewer: _reviewer,
            Store: new ReviewStore(bench.ResultsFolder),
            IsOfSpec: false,
            CasesOf: ReviewCases.Of,
            CreateKey: CreateKey,
            ReadJudgedBy: setup => ReviewRules.Read(bench.Files, setup),
            ReviewAsync: ReviewAsync));
        _fallback = new ReviewFallback(bench.Files, bench.ResultsFolder);
    }

    public async Task<ReviewTestResult> RunAsync(IReadOnlyList<ModelChoice> reviewers)
    {
        List<Round> rounds = [];
        foreach (Setup skilled in _runs.ListSkilledSetups(reviewers))
        {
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

    private async Task<Round> ReviewModelAsync(Setup skilled)
    {
        Round round = await FinishAllAsync(skilled);
        if (round.Result is not ReviewTestResult.Done done || _bench.IsOfNamedTickets)
        {
            return round;
        }

        ReviewStanding standing = _fallback.Judge(await _runs.ReadDecidingAsync(skilled));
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
        ReviewsMade made = await _runs.FinishAllAsync(setup);
        return new Round(setup.Writer, made.Result) { HasNewReview = made.HasNewReview };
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

    private static RunKey CreateKey(RunKey setupKey, PlannedReview planned)
    {
        RunKey caseKey = RunKey.ForCase(setupKey, planned.Case);

        return planned.Setup.UsesSkills
            ? RunKey.ForPrompt(caseKey, ChainReview.WritePrompt(ticketName: "<KEY>"))
            : caseKey;
    }

    private Task<ReviewOutcome> ReviewAsync(PlannedReview planned, RunRecord record)
    {
        PlannedReview shown = planned with { Ticket = planned.Ticket.ShowingFinalSpec() };
        return shown.Setup.UsesSkills
            ? _chain.RunAsync(shown.Ticket, shown.Case, shown.Setup, record)
            : ReviewByBenchPromptAsync(shown, record);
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

    private sealed record Round(ModelChoice Model, ReviewTestResult Result)
    {
        public bool HasNewReview { get; init; }

        public ReviewStanding Standing { get; init; } = ReviewStanding.Holds;
    }
}

public sealed record ReviewBench(
    RepositoryFiles Files,
    ISessionRunner Sessions,
    Func<ModelChoice, Task<LoadedModel>> LoadModelAsync,
    RunOptions Options,
    string ResultsFolder,
    TimeProvider Time,
    TextWriter Output)
{
    public IReadOnlyList<Ticket> NamedTickets { get; init; } = [];

    public int Repeats { get; init; } = ReviewRuns.Repeats;

    public bool IsOfNamedTickets => NamedTickets.Count > 0;

    public IReadOnlyList<Ticket> ListTickets() =>
        IsOfNamedTickets ? NamedTickets : Ticket.ReadAll(Files.BenchFolder);
}

public abstract record ReviewTestResult
{
    public sealed record Done(IReadOnlyList<ReviewResult> Results) : ReviewTestResult;

    public sealed record Stopped(string Reason) : ReviewTestResult;
}
