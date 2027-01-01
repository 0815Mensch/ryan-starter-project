using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockScoring : IDisposable
{
    public const string Rubric = "Score every change from 1 to 5.";

    public const string SpecRubric = "Score every spec from 1 to 5.";

    public const string ReferenceLine = "the reference's line";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private int _runs;

    public MockScoring()
    {
        MockWriterPrompt.Write(Files);
        WriteBenchFile(file: "judge.md", text: Rubric);
        WriteBenchFile(file: "judge-spec.md", text: SpecRubric);
        File.WriteAllText(Ticket.ReferenceDiff, CreateFeeDiff($"// {ReferenceLine}"));
    }

    public RepositoryFiles Files => _repository.Files;

    public string ResultsFolder => Path.Combine(Files.Root, ResultStore.FolderName);

    public MockJudgeSessions Sessions { get; } = new MockJudgeSessions();

    public string JudgeModel { get; set; } = MockJudgeSessions.ModelId;

    public StringWriter Output { get; } = new StringWriter();

    public Ticket Ticket => ReadTicket(MockRepository.TicketName);

    public Ticket AddTicket(string name)
    {
        _repository.AddTicket(name);
        return ReadTicket(name);
    }

    public static string CreateNewFileDiff(string file, string line) =>
        $"""
        diff --git a/{file} b/{file}
        new file mode 100644
        --- /dev/null
        +++ b/{file}
        @@ -0,0 +1 @@
        +{line}

        """.Replace("\r\n", "\n", StringComparison.Ordinal);

    public static string CreateFeeDiff(string line) => string.Join(
        '\n',
        [
            $"diff --git a/{MockRepository.CodeFile} b/{MockRepository.CodeFile}",
            .. MockDiff.ChangeCents(from: MockRepository.StartLine, lineAfter: "}", to: line),
            "",
        ]);

    public static string CreateDiffWorth(int points, string name) => CreateFeeDiff($"// {name}, worth {points}");

    public static string CreateSpecWorth(int points, string name) =>
        $"# Late fee\n\n## Acceptance criteria\n- [ ] 1. The {name} fee, worth {points}.";

    public RunResult AddRun(string diff) => Add(diff, run => run);

    public void AddSpecRun(string spec) => AddSpec(spec, run => run);

    public void AddSpec(string spec, Func<SpecResult, SpecResult> change)
    {
        SpecResult run = change(CreateSpecResult(++_runs));
        Setup setup = Setup.Parse(run.Setup);
        string folder = Store.CreateEmptySpecRunFolder(run.Ticket, setup, run.Repeat, run.Place);
        File.WriteAllText(Path.Combine(folder, ResultStore.SpecFile), spec);
        Store.Save(run);
    }

    public void ChangeSpecJudge(string spec, string model) =>
        new ScoreStore(ResultsFolder).Save(
            Assert.Single(ReadSpecScores(), score => score.SpecHash == ShownSpec.Of(spec).Hash)
                with { JudgeModel = model });

    public void AddReferenceSpecRun(Func<SpecResult, SpecResult> change) =>
        new ResultStore(Path.Combine(ResultsFolder, ReferenceSpec.StoreFolder))
            .Save(change(CreateSpecResult(++_runs) with { Setup = "fable@high+skills-continuous" }));

    public async Task AddHoleAsync(string storeFolder, string run, string call)
    {
        string store = Path.Combine(ResultsFolder, storeFolder);
        string runFolder = Path.Combine(store, run);
        using RunRecord record = new RunRecord(runFolder);
        await new HoleStore(store).SaveAsync(runFolder, record, [call]);
    }

    public RunResult Add(string diff, Func<RunResult, RunResult> change)
    {
        RunResult run = change(CreatePassed(++_runs));
        Store.Save(run);
        string folder = Store.RunFolder(run.Ticket, Setup.Parse(run.Setup), run.Repeat, run.Place);
        File.WriteAllText(Path.Combine(folder, ResultStore.ChangeFile), diff);
        return run;
    }

    public ReviewResult SavePlantedReview(string findings)
    {
        Ticket ticket = _repository.AddPlantedChanges(MockRepository.TicketName);
        ReviewResult review = MockReviewResults.Create(Files, ticket, caseName: "planted-1", findings: findings);
        new ReviewStore(ResultsFolder).Save(review);
        return review;
    }

    public void WriteBenchFile(string file, string text) =>
        TestFile.Write(Path.Combine(Files.BenchFolder, file), text);

    public void StopAfterSessions(int sessions) =>
        Sessions.Answer = prompt => Sessions.Requests.Count <= sessions
            ? MockJudgeSessions.Reply(Sessions.ScoreByMark(prompt))
            : MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp);

    public Task<JudgeResult> JudgeAsync(int seed = 1) =>
        new Judge(
            Files,
            Sessions,
            _ => Task.FromResult(JudgeModel),
            new JudgeOptions(ResultsFolder, TimeSpan.FromMinutes(1), new Random(seed), Output)).RunAsync();

    public Task<JudgeResult> JudgeSpecsAsync(int seed = 1) =>
        new SpecJudge(
            Files,
            Sessions,
            _ => Task.FromResult(JudgeModel),
            new JudgeOptions(ResultsFolder, TimeSpan.FromMinutes(1), new Random(seed), Output)).RunAsync();

    public IReadOnlyList<Score> ReadScores() => ReadStored<Score>(MockRepository.TicketName);

    public IReadOnlyList<SpecScore> ReadSpecScores() =>
        ReadStored<SpecScore>(Path.Combine(ScoreStore.SpecFolderName, MockRepository.TicketName));

    public int ReadSpecPoints(string spec) =>
        Assert.Single(ReadSpecScores(), score => score.SpecHash == ShownSpec.Of(spec).Hash).Points;

    public int ReadPoints(string diff) =>
        Assert.Single(ReadScores(), score => score.DiffHash == CodeChange.Of(diff).Hash).Points;

    public void RewriteScores(Func<Score, Score> change)
    {
        ScoreStore store = new ScoreStore(ResultsFolder);
        foreach (Score score in ReadScores())
        {
            store.Save(change(score));
        }
    }

    public void RewriteSpecScores(Func<SpecScore, SpecScore> change)
    {
        ScoreStore store = new ScoreStore(ResultsFolder);
        foreach (SpecScore score in ReadSpecScores())
        {
            store.Save(change(score));
        }
    }

    public Task<ExitCode> RunCommandAsync(params string[] arguments) =>
        new CommandLine(
            Sessions,
            _ => Task.FromResult(JudgeModel),
            new Dictionary<string, string>(StringComparer.Ordinal),
            Output).RunAsync(arguments, Files.Root);

    public void Dispose()
    {
        Output.Dispose();
        _repository.Dispose();
    }

    private ResultStore Store => new ResultStore(ResultsFolder);

    private Ticket ReadTicket(string name) =>
        Ticket.ReadAll(Files.BenchFolder).Single(ticket => ticket.Name == name);

    private IReadOnlyList<T> ReadStored<T>(string scoreFolder)
        where T : class
    {
        DirectoryInfo folder =
            new DirectoryInfo(Path.Combine(ResultsFolder, ScoreStore.FolderName, scoreFolder));
        IEnumerable<FileInfo> files = folder.Exists ? folder.EnumerateFiles("*.json") : [];
        return [.. files.Select(file => Read<T>(file.FullName))];
    }

    private static T Read<T>(string file)
        where T : class
    {
        Assert.True(JsonFile.TryRead(file, out T? score));
        return score;
    }

    private RunResult CreatePassed(int repeat) =>
        new RunResult(
            Ticket: MockRepository.TicketName,
            Tier: 2,
            Setup: "haiku@low",
            Repeat: repeat,
            Key: new RunKey(Ticket: RunKey.HashTicket(Files, Ticket), Shared: "shared"),
            Versions: [],
            IsPassed: true,
            Reason: FailReason.None,
            HasPassedHidden: true,
            HasPassedCheck: true,
            HasTouchedRules: false,
            Flags: [],
            ReviewRounds: 0,
            ReviewVerdict: "",
            Turns: 1,
            Usage: [],
            Place: BuildPlace.Local,
            RegradedFrom: "");

    private SpecResult CreateSpecResult(int repeat) =>
        new SpecResult(
            Ticket: MockRepository.TicketName,
            Tier: 2,
            Setup: "haiku@low+skills-continuous",
            Repeat: repeat,
            Key: new RunKey(Ticket: RunKey.HashSpecTestTicket(Files, Ticket), Shared: "shared"),
            Reason: FailReason.None,
            Reply: null,
            Usage: [],
            Place: BuildPlace.Local);
}
