using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Tests.Mocks;

internal sealed class MockFinals : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _output = new StringWriter();

    private readonly IReadOnlyList<ModelChoice> _models;

    private readonly MockSessions _sessions;

    private bool _areBroken;

    public MockFinals(IReadOnlyList<ModelChoice> models)
    {
        _models = models;
        _sessions = new MockSessions(_ => _areBroken
            ? MockSessions.Finish("")
            : MockSessions.ReadFixture("session.jsonl"));
        MockWriterPrompt.Write(_repository.Files);
        MockSkills.Write(_repository.Files);
        foreach (string ticket in FirstStage.TicketNames)
        {
            _repository.AddTicket(ticket);
        }

        foreach (Ticket ticket in Ticket.ReadAll(_repository.Files.BenchFolder))
        {
            MockSkills.WriteStory(ticket);
        }
    }

    public int Sessions => _sessions.Requests.Count;

    private string ResultsFolder => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    private ResultStore Store => new ResultStore(ResultsFolder);

    public void Dispose()
    {
        _repository.Dispose();
        _output.Dispose();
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

    public void BreakSessions() => _areBroken = true;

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

    public void DeleteRun(Wrapper wrapper, ReviewMethod method, int repeat)
    {
        RunResult run = ReadRuns().First(run => run.Is(wrapper, method) && run.Repeat == repeat);
        Directory.Delete(
            Store.RunFolder(run.Ticket, Setup.FromFolderName(run.Setup), repeat, run.Place),
            recursive: true);
    }

    public void WriteRecord(string file, string text) => TestFile.Write(Path.Combine(ResultsFolder, file), text);

    public string ReadRecord(string file) => File.ReadAllText(Path.Combine(ResultsFolder, file));

    private (TicketRun Run, RepeatedRuns Repeated) CreateRuns()
    {
        RunOptions options = new RunOptions(
            Store,
            MockReviewedRun.UsualLimits,
            MockBuildHost.PassingAs(BuildPlace.Sandbox));
        TicketRun run = new TicketRun(_repository.Files, _sessions, MockSessions.LoadModelAsync, options);
        return (run, new RepeatedRuns(run, options, TimeProvider.System, _output));
    }
}

internal static class MockRunResults
{
    public static bool Is(this RunResult run, Wrapper wrapper, ReviewMethod method)
    {
        Setup setup = Setup.FromFolderName(run.Setup);
        return setup.LocalWrapper == wrapper && setup.Method == method;
    }
}
