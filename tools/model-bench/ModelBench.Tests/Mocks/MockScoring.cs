using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockScoring : IDisposable
{
    public const string Rubric = "Score every change from 1 to 5.";

    public const string ReferenceLine = "the reference's line";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private int _runs;

    public MockScoring()
    {
        MockWriterPrompt.Write(Files);
        WriteBenchFile(file: "judge.md", text: Rubric);
        File.WriteAllText(Ticket.ReferenceDiff, CreateFileDiff(file: "src/Toolshed/Fee.cs", line: ReferenceLine));
    }

    public RepositoryFiles Files => _repository.Files;

    public string ResultsFolder => Path.Combine(Files.Root, ResultStore.FolderName);

    public MockJudgeSessions Sessions { get; } = new MockJudgeSessions();

    public string JudgeModel { get; set; } = MockJudgeSessions.ModelId;

    public StringWriter Output { get; } = new StringWriter();

    public Ticket Ticket => _repository.ReadTicket();

    public static string CreateFileDiff(string file, string line) =>
        $"""
        diff --git a/{file} b/{file}
        index 1111111..2222222 100644
        --- a/{file}
        +++ b/{file}
        @@ -1 +1 @@
        -old
        +{line}

        """.Replace("\r\n", "\n", StringComparison.Ordinal);

    public static string CreateDiffWorth(int points, string name) =>
        CreateFileDiff(file: "src/Toolshed/Fee.cs", line: $"// {name}, worth {points}");

    public RunResult AddRun(string diff) => Add(diff, run => run);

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
        ReviewCase reviewCase = ReviewCases.Of(ticket).Single(found => found.Name == "planted-1");
        RunKey ticketKey = new RunKey(Ticket: RunKey.HashTicket(Files, ticket), Shared: "shared");
        ReviewResult review = new ReviewResult(
            Ticket: ticket.Name,
            Case: reviewCase.Name,
            Setup: "haiku@low",
            Repeat: 1,
            Key: RunKey.ForCase(ticketKey, reviewCase),
            Verdict: ReviewVerdict.NotClean,
            Findings: findings,
            Reason: FailReason.None,
            Usage: [],
            ServerRequests: 0,
            Versions: [],
            Place: BuildPlace.Sandbox);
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

    public IReadOnlyList<Score> ReadScores()
    {
        DirectoryInfo folder = new DirectoryInfo(Path.Combine(ResultsFolder, ScoreStore.FolderName));
        IEnumerable<FileInfo> files =
            folder.Exists ? folder.EnumerateFiles("*.json", SearchOption.AllDirectories) : [];
        return [.. files.Select(file => Read(file.FullName))];
    }

    public int ReadPoints(string diff) =>
        Assert.Single(ReadScores(), score => score.DiffHash == CodeChange.Of(diff).Hash).Points;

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

    private static Score Read(string file)
    {
        Assert.True(JsonFile.TryRead(file, out Score? score));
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
}
