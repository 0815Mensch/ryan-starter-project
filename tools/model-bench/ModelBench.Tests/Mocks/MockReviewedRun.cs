using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockReviewedRun : IDisposable
{
    public const string WriterSession = "writer-session";

    public const string ReviewText = "Review the change.";

    public const string FindsFault =
        "Findings:\n- Important: src/Toolshed/Fee.cs:4: The fee is wrong.\n\nVerdict: Not clean";

    public const string FindsNothing = "Findings:\n- none\n\nVerdict: Clean";

    public const int TurnsOfACall = 3;

    public const int TokensOfACall = 10;

    public static readonly Limits UsualLimits = new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1);

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly Queue<ProcessOutcome> _reviews = [];

    public MockReviewedRun(params string[] reviews)
    {
        MockWriterPrompt.Write(_repository.Files);
        TestFile.Write(Path.Combine(_repository.Files.BenchFolder, "review.md"), ReviewText);
        foreach (string review in reviews)
        {
            _reviews.Enqueue(Finish($"review-{_reviews.Count + 1}", CreateModelId("sonnet"), review));
        }

        Sessions = new MockSessions(Answer);
    }

    public MockSessions Sessions { get; }

    public Action<SessionRequest> Write { get; init; } = _ => { };

    public Action<SessionRequest> Review { get; set; } = _ => { };

    public MockBuildHost Host { get; init; } = MockBuildHost.Passing;

    public Limits Limits { get; init; } = UsualLimits;

    public string Setup { get; init; } = "haiku@low/sonnet@high";

    public IEnumerable<SessionRequest> WriterCalls => Sessions.Requests.Where(call => call.Role == Role.Writer);

    public IEnumerable<SessionRequest> ReviewerCalls => Sessions.Requests.Where(call => call.Role == Role.Reviewer);

    public string RunFolder => Store.RunFolder(
        MockRepository.TicketName,
        ModelBench.Sessions.Setup.Parse(Setup),
        repeat: 1,
        Host.Place);

    private ResultStore Store => new ResultStore(Path.Combine(_repository.Files.Root, ResultStore.FolderName));

    public static string CreateModelId(string name) => $"claude-{name}-exact";

    public void AddReview(ProcessOutcome outcome) => _reviews.Enqueue(outcome);

    public Task<TicketRunOutcome> RunAsync() =>
        new TicketRun(
            _repository.Files,
            Sessions,
            model => Task.FromResult(CreateModelId(model.Name)),
            new RunOptions(Store, Limits, Host))
            .RunAsync(_repository.ReadTicket(), ModelBench.Sessions.Setup.Parse(Setup), repeat: 1);

    public async Task<RunResult> RunToResultAsync() => Assert.IsType<Stored>(await RunAsync()).Result;

    public string ReadRunFile(string name) => File.ReadAllText(Path.Combine(RunFolder, name));

    public void Dispose() => _repository.Dispose();

    private static Finished Finish(string session, string model, string reply)
    {
        object[] events =
        [
            new { type = "system", subtype = "init", session_id = session, model },
            new
            {
                type = "result",
                terminal_reason = "completed",
                is_error = false,
                result = reply,
                num_turns = TurnsOfACall,
                modelUsage = new Dictionary<string, object> { [model] = new { outputTokens = TokensOfACall } },
            },
        ];
        return MockSessions.Finish(string.Join('\n', events.Select(entry => JsonSerializer.Serialize(entry))));
    }

    private ProcessOutcome Answer(SessionRequest request)
    {
        if (request.Role == Role.Reviewer)
        {
            Review(request);
            return _reviews.Dequeue();
        }

        Write(request);
        return Finish(WriterSession, request.ExactModel, "Done.");
    }
}
