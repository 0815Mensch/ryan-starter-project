using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Tests.Mocks;

internal sealed class MockFinals : IDisposable
{
    private readonly MockRepository _repository = MockStageRepository.Create();

    private readonly StringWriter _output = new StringWriter();

    private readonly IReadOnlyList<ModelChoice> _models;

    private readonly MockSessions _sessions;

    private bool _areBroken;

    private int _sessionsWithAServer = int.MaxValue;

    public MockFinals(IReadOnlyList<ModelChoice> models)
    {
        _models = models;
        _sessions = new MockSessions(_ => _areBroken
            ? MockSessions.Finish("")
            : MockSessions.ReadFixture("session.jsonl"));
    }

    public int Sessions => _sessions.Requests.Count;

    public string Output => _output.ToString();

    public RepositoryFiles Files => _repository.Files;

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    private ResultStore Store => new ResultStore(ResultsFolder);

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
    }

    public void CopyResultsOf(MockFinals other)
    {
        foreach (string file in Directory.GetFiles(other.ResultsFolder, "*", Workspace.EveryEntry))
        {
            string copy = Path.Combine(ResultsFolder, Path.GetRelativePath(other.ResultsFolder, file));
            Directory.CreateDirectory(Path.Combine(copy, ".."));
            File.Copy(file, copy);
        }
    }

    public async Task ScreenAsync(IReadOnlyList<Wrapper> wrappers)
    {
        await RunFirstStageAsync(wrappers);
        await RunSecondStageAsync(wrappers);
    }

    public Task RunFirstStageAsync(IReadOnlyList<Wrapper> wrappers)
    {
        (TicketRun run, RepeatedRuns repeated) = CreateRuns();
        return new FirstStage(repeated, run, _repository.Files, ResultsFolder).RunAsync(wrappers, _models);
    }

    public Task RunSecondStageAsync(IReadOnlyList<Wrapper> wrappers)
    {
        (TicketRun run, RepeatedRuns repeated) = CreateRuns();
        return new SecondStage(repeated, run, _repository.Files, ResultsFolder).RunAsync(wrappers, _models);
    }

    public Task<FinalsResult> RunAsync(IReadOnlyList<Wrapper> wrappers, params Wrapper[] withoutSubagents)
    {
        (TicketRun run, RepeatedRuns repeated) = CreateRuns();
        Finals finals = new Finals(repeated, run, _repository.Files, ResultsFolder)
        {
            WithoutSubagents = new HashSet<Wrapper>(withoutSubagents),
        };
        return finals.RunAsync(wrappers, _models);
    }

    public Task<ExitCode> RunCommandAsync(IReadOnlyList<Wrapper> wrappers)
    {
        (TicketRun run, RepeatedRuns repeated) = CreateRuns();
        StageCommand command = new StageCommand(repeated, run, _repository.Files, ResultsFolder, _output);
        return command.RunAsync(new FinalsStage(new StageCall(wrappers, _models), CommandArguments: []));
    }

    public Task<JudgeResult> JudgeAsync()
    {
        TestFile.Write(Path.Combine(_repository.Files.BenchFolder, "judge.md"), MockScoring.Rubric);
        JudgeOptions options =
            new JudgeOptions(ResultsFolder, TimeSpan.FromMinutes(1), new Random(1), _output);
        MockJudgeSessions judge = new MockJudgeSessions();
        return new Judge(_repository.Files, judge, _ => Task.FromResult(MockJudgeSessions.ModelId), options)
            .RunAsync();
    }

    public void BreakSessions() => _areBroken = true;

    public void LoseModelServerAfterOneSession()
    {
        BreakSessions();
        _sessionsWithAServer = Sessions;
    }

    public string CommitAll() => _repository.CommitAll();

    public Task<ExitCode> RunReportAsync() =>
        MockCommandLine.Create(_sessions, _output).RunAsync(["--report"], _repository.Files.Root);

    public IReadOnlyList<RunResult> ReadRuns() => Store.ReadAll();

    public int[] ListRepeats(Wrapper wrapper, ReviewMethod method, string ticket) =>
    [
        .. ReadRuns()
            .Where(run => run.Is(wrapper, method) && run.Ticket == ticket)
            .Select(run => run.Repeat)
            .Order(),
    ];

    public void Change(Func<RunResult, bool> which, Func<RunResult, RunResult> change)
    {
        foreach (RunResult run in ReadRuns().Where(which))
        {
            Store.Save(change(run));
        }
    }

    public void Follow(Wrapper wrapper, ReviewMethod method) =>
        Change(run => run.Is(wrapper, method), run => run with { WorkflowFollowed = true });

    public void WriteChange(Wrapper wrapper, ReviewMethod method, string diff)
    {
        foreach (RunResult run in ReadRuns().Where(run => run.Is(wrapper, method)))
        {
            File.WriteAllText(Path.Combine(FindRunFolder(run), ResultStore.ChangeFile), diff);
        }
    }

    public void DeleteRun(Wrapper wrapper, ReviewMethod method, int repeat)
    {
        RunResult run = ReadRuns().First(run => run.Is(wrapper, method) && run.Repeat == repeat);
        Directory.Delete(FindRunFolder(run), recursive: true);
    }

    public void WriteRecord(string file, string text) => TestFile.Write(Path.Combine(ResultsFolder, file), text);

    public string ReadRecord(string file) => File.ReadAllText(Path.Combine(ResultsFolder, file));

    private string FindRunFolder(RunResult run) =>
        Store.RunFolder(run.Ticket, Setup.FromFolderName(run.Setup), run.Repeat, run.Place);

    private (TicketRun Run, RepeatedRuns Repeated) CreateRuns() => MockStageRuns.Create(
        _repository.Files,
        _sessions,
        new MockTime(DateTimeOffset.UnixEpoch),
        _output,
        LoadModelAsync);

    private Task<LoadedModel> LoadModelAsync(ModelChoice model) => Sessions > _sessionsWithAServer
        ? throw new InvalidOperationException("The model server is gone.")
        : MockSessions.LoadModelAsync(model);
}

internal static class MockRunResults
{
    public static bool Is(this RunResult run, Wrapper wrapper, ReviewMethod method)
    {
        Setup setup = Setup.FromFolderName(run.Setup);
        return setup.LocalWrapper == wrapper && setup.Method == method;
    }
}
