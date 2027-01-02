using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockReference : IDisposable
{
    public const string MendedLine = "    public const int Cents = 7;";

    public const string FinalizedSpec =
        "# Late fee\n\n## Description\nFinalized by the solving run.\n\n## Acceptance criteria\n";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _log = new StringWriter();

    private readonly List<string> _seenFiles = [];

    public MockReference()
    {
        Sessions = new MockSessions(Answer);
        MockWriterPrompt.Write(_repository.Files);
        MockReviewPrompt.Write(_repository.Files);
        MockSkills.Write(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
    }

    public MockSessions Sessions { get; }

    public MockBuildHost Host { get; init; } = MockBuildHost.Passing;

    public string Reply { get; init; } = "Done.";

    public string Review { get; init; } = MockReviewedRun.FindsNothing;

    public Queue<string> EarlierReviews { get; init; } = new Queue<string>();

    public string ExtraFile { get; init; } = "";

    public string WrittenSpec { get; init; } = FinalizedSpec;

    public string FixReply { get; init; } = "Done.";

    public int UsedUpCalls { get; init; }

    public bool IsBroken { get; init; }

    private int _usedUp;

    public Func<SessionRequest, Finished, Finished> Alter { get; set; } = (_, session) => session;

    public IReadOnlyList<string> SeenFiles => _seenFiles;

    public string Log => _log.ToString().Replace('\\', '/');

    public string ReferenceFile => _repository.ReadTicket().ReferenceDiff;

    public static MockBuildHost Failing(string program) =>
        new MockBuildHost(command => Build(hasPassed: command.FileName != program));

    public static MockBuildHost CheckFailingWithout(string file) =>
        new MockBuildHost(command =>
            Build(hasPassed: command.FileName != "sh" || File.Exists(Path.Combine(command.Folder, file))));

    public string FinalSpecFile => _repository.ReadTicket().FinalSpecFile;

    public string ApprovedSpecFile => _repository.ReadTicket().SpecFile;

    public string ReadReference() => File.ReadAllText(ReferenceFile);

    public void ChangeReviewPrompt() =>
        File.AppendAllText(Path.Combine(_repository.Files.BenchFolder, "review.md"), "changed\n");

    public Task<ReferenceResult> CreateOrDeleteAsync() =>
        CreateCommand().CreateOrDeleteAsync(_repository.ReadTicket());

    public Task<bool> CreateOrDeleteAllAsync() => CreateCommand().CreateOrDeleteAllAsync([_repository.ReadTicket()]);

    public IReadOnlyList<string> FindTranscripts() =>
        [.. Directory.EnumerateFiles(ResultsFolder, "transcript-*.jsonl", SearchOption.AllDirectories)];

    public async Task AssertRejectedAsync(string why)
    {
        Rejected rejected = Assert.IsType<Rejected>(await CreateOrDeleteAsync());

        Assert.Contains(why, rejected.Why, StringComparison.Ordinal);
        Assert.False(File.Exists(ReferenceFile), "No reference is stored.");
        Assert.False(File.Exists(FinalSpecFile), "No finalized spec is stored.");
    }

    public void Dispose()
    {
        _repository.Dispose();
        _log.Dispose();
    }

    private static Task<BuildRun> Build(bool hasPassed) =>
        Task.FromResult<BuildRun>(
            new Ran(new Finished(ExitCode: hasPassed ? 0 : 1, Output: "built", Errors: "")));

    public string ResultsFolder => Path.Combine(BenchResults, Reference.StoreFolder);

    public string WriteReport() => Report.Write(ReportInputs.Read(_repository.Files, BenchResults));

    private string BenchResults => Path.Combine(_repository.Files.Root, ResultStore.FolderName);

    private Reference CreateCommand()
    {
        RunOptions options = new RunOptions(new ResultStore(ResultsFolder), MockReviewedRun.UsualLimits, Host);
        SolverSessions solvers = new SolverSessions(
            Sessions,
            model => Task.FromResult(MockReviewedRun.CreateModelId(model.Name)),
            new MockTime(DateTimeOffset.FromUnixTimeSeconds(MockSessions.ResetSeconds)));
        return new Reference(_repository.Files, solvers, options, _log);
    }

    private Finished Answer(SessionRequest request)
    {
        if (IsBroken)
        {
            return MockSessions.Finish("");
        }

        if (_usedUp < UsedUpCalls)
        {
            _usedUp++;
            return MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp);
        }

        _seenFiles.AddRange(Directory.EnumerateFiles(request.Folder, "*", SearchOption.AllDirectories));
        if (request.Role == Role.Writer)
        {
            Write(request.Folder);
        }

        return Alter(
            request,
            MockReviewedRun.Finish(
                session: request.Role == Role.Writer ? MockReviewedRun.WriterSession : "review",
                model: request.ExactModel,
                reply: request.Role == Role.Writer ? ReplyOfWriter(request) : ReplyOfReviewer()));
    }

    private string ReplyOfWriter(SessionRequest request) => request.ResumeId.Length > 0 ? FixReply : Reply;

    private string ReplyOfReviewer() => EarlierReviews.TryDequeue(out string? review) ? review : Review;

    private void Write(string copy)
    {
        string code = Path.Combine(copy, MockRepository.CodeFile);
        string mended = File.ReadAllText(code).Replace(MockRepository.StartLine, MendedLine, StringComparison.Ordinal);
        File.WriteAllText(code, mended);
        if (WrittenSpec.Length > 0)
        {
            File.WriteAllText(Path.Combine(copy, Ticket.LocateSpecInCopy(MockRepository.TicketName)), WrittenSpec);
        }

        if (ExtraFile.Length > 0)
        {
            TestFile.Write(Path.Combine(copy, ExtraFile), "extra\n");
        }
    }
}
