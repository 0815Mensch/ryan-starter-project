using ModelBench.Authoring;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockReference : IDisposable
{
    public const string MendedLine = "    public const int Cents = 7;";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly StringWriter _log = new StringWriter();

    private readonly List<string> _seenFiles = [];

    public MockReference()
    {
        Sessions = new MockSessions(Answer);
        MockWriterPrompt.Write(_repository.Files);
        MockReviewPrompt.Write(_repository.Files);
    }

    public MockSessions Sessions { get; }

    public MockBuildHost Host { get; init; } = MockBuildHost.Passing;

    public string Reply { get; init; } = "Done.";

    public string Review { get; init; } = MockReviewedRun.FindsNothing;

    public string ExtraFile { get; init; } = "";

    public bool IsUsedUp { get; init; }

    public IReadOnlyList<string> SeenFiles => _seenFiles;

    public string Log => _log.ToString().Replace('\\', '/');

    public string ReferenceFile => _repository.ReadTicket().ReferenceDiff;

    public static MockBuildHost Failing(string program) =>
        new MockBuildHost(command => Build(hasPassed: command.FileName != program));

    public static MockBuildHost CheckFailingWithout(string file) =>
        new MockBuildHost(command =>
            Build(hasPassed: command.FileName != "sh" || File.Exists(Path.Combine(command.Folder, file))));

    public string ReadReference() => File.ReadAllText(ReferenceFile);

    public Task<ReferenceResult> CreateAsync() => CreateCommand().CreateAsync(_repository.ReadTicket());

    public Task<bool> AreCreatedAsync() => CreateCommand().AreCreatedAsync([_repository.ReadTicket()]);

    public async Task AssertRejectedAsync(string why)
    {
        Rejected rejected = Assert.IsType<Rejected>(await CreateAsync());

        Assert.Contains(why, rejected.Why, StringComparison.Ordinal);
        Assert.False(File.Exists(ReferenceFile), "No reference is stored.");
    }

    public void Dispose()
    {
        _repository.Dispose();
        _log.Dispose();
    }

    private static Task<BuildRun> Build(bool hasPassed) =>
        Task.FromResult<BuildRun>(
            new Ran(new Finished(ExitCode: hasPassed ? 0 : 1, Output: "built", Errors: "")));

    private Reference CreateCommand()
    {
        string results = Path.Combine(_repository.Files.Root, ResultStore.FolderName, Reference.StoreFolder);
        RunOptions options = new RunOptions(new ResultStore(results), MockReviewedRun.UsualLimits, Host);
        return new Reference(
            _repository.Files,
            Sessions,
            model => Task.FromResult(MockReviewedRun.CreateModelId(model.Name)),
            options,
            _log);
    }

    private Finished Answer(SessionRequest request)
    {
        if (IsUsedUp)
        {
            return MockSessions.FinishWithTooManyRequests(MockSessions.UsedUp);
        }

        _seenFiles.AddRange(Directory.EnumerateFiles(request.Folder, "*", SearchOption.AllDirectories));
        if (request.Role == Role.Writer)
        {
            Write(request.Folder);
        }

        return MockReviewedRun.Finish(
            session: request.Role == Role.Writer ? MockReviewedRun.WriterSession : "review",
            model: request.ExactModel,
            reply: request.Role == Role.Writer ? Reply : Review);
    }

    private void Write(string copy)
    {
        string code = Path.Combine(copy, MockRepository.CodeFile);
        string mended = File.ReadAllText(code).Replace(MockRepository.StartLine, MendedLine, StringComparison.Ordinal);
        File.WriteAllText(code, mended);
        if (ExtraFile.Length > 0)
        {
            TestFile.Write(Path.Combine(copy, ExtraFile), "extra\n");
        }
    }
}
