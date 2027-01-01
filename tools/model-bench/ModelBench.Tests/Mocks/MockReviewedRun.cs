using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockReviewedRun : IDisposable
{
    public const string WriterSession = "writer-session";

    public const string FindsFault =
        "Findings:\n- Important: src/Toolshed/Fee.cs:4: The fee is wrong.\n\nVerdict: Not clean";

    public const string FindsNothing = "Findings:\n- none\n\nVerdict: Clean";

    public const string FindsSomethingSmall =
        "Findings:\n- Minor: src/Toolshed/Fee.cs:4: The name is unclear.\n\nVerdict: Clean";

    public const int TurnsOfACall = 3;

    public const int TokensOfACall = 10;

    public static readonly Limits UsualLimits = new Limits(Turns: 20, SessionMinutes: 5, BuildMinutes: 1);

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly Queue<ProcessOutcome> _reviews;

    private int _writerSessions;

    public MockReviewedRun(params string[] reviews)
    {
        _reviews = new Queue<ProcessOutcome>(
            reviews.Select((review, index) => FinishReview($"review-{index + 1}", review)));
        Sessions = new MockSessions(Answer);
    }

    public MockSessions Sessions { get; }

    public LaunchSurface? FirstLists { get; init; }

    public string FirstReply { get; init; } = "Done.";

    public Queue<string> LaterReplies { get; init; } = [];

    public Func<string, ProcessOutcome> Fix { get; init; } =
        model => Finish(session: WriterSession, model: model, reply: "Done.");

    public Action<SessionRequest> Write { get; set; } = _ => { };

    public Action<SessionRequest> Review { get; set; } = _ => { };

    public MockBuildHost Host { get; init; } = MockBuildHost.Passing;

    public Limits Limits { get; init; } = UsualLimits;

    public string Setup { get; init; } = "haiku@low/sonnet@high";

    public string ApprovedSpec { get; init; } = MockRepository.SpecText;

    public ReviewerChoice ReviewerAfterSkills { get; init; } = new NoReviewer();

    public IReadOnlyList<string> SubagentPrompts { get; init; } = [];

    public string SubagentAnswer { get; init; } = "";

    public int FirstReplyTurns { get; init; } = TurnsOfACall;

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

    public Task<TicketRunOutcome> RunAsync()
    {
        MockWriterPrompt.Write(_repository.Files);
        MockReviewPrompt.Write(_repository.Files);
        MockSkills.Write(_repository.Files);
        MockSkills.WriteStory(_repository.ReadTicket());
        File.WriteAllText(_repository.ReadTicket().SpecFile, ApprovedSpec);
        TicketRun run = new TicketRun(
            _repository.Files,
            Sessions,
            model => Task.FromResult(new LoadedModel(CreateModelId(model.Name), RunInputs.ModelsOwnContext)),
            new RunOptions(Store, Limits, Host) { ReviewerAfterSkills = ReviewerAfterSkills });
        return run.RunAsync(_repository.ReadTicket(), ModelBench.Sessions.Setup.Parse(Setup), repeat: 1);
    }

    public async Task<RunResult> RunToResultAsync() => Assert.IsType<Stored>(await RunAsync()).Result;

    public string ReadRunFile(string name) => File.ReadAllText(Path.Combine(RunFolder, name));

    public void Dispose() => _repository.Dispose();

    public static Finished FinishReview(string session, string review) =>
        Finish(session: session, model: CreateModelId("sonnet"), reply: review);

    public static Finished Finish(string session, string model, string reply, int turns = TurnsOfACall)
    {
        object[] events =
        [
            new { type = "system", subtype = "init", session_id = session, model },
            .. Enumerable.Range(1, turns).Select(number => CreateAnswer(model, $"answer-{number}")),
            new
            {
                type = "result",
                terminal_reason = "completed",
                is_error = false,
                result = reply,
                num_turns = turns,
                modelUsage = new Dictionary<string, object> { [model] = new { outputTokens = TokensOfACall } },
            },
        ];
        return MockSessions.Finish(string.Join('\n', events.Select(entry => JsonSerializer.Serialize(entry))));
    }

    public static Finished AddSubagentCalls(Finished finished, IEnumerable<string> prompts, string answer)
    {
        IEnumerable<string> calls = prompts
            .SelectMany((prompt, number) => CreateSubagentCall($"subagent-{number}", prompt, answer))
            .Select(entry => JsonSerializer.Serialize(entry));
        return finished with { Output = string.Join('\n', calls.Append(finished.Output)) };
    }

    private ProcessOutcome Answer(SessionRequest request)
    {
        if (request.Role == Role.Reviewer)
        {
            Review(request);
            return _reviews.Dequeue();
        }

        Write(request);
        if (request.ResumeId.Length > 0)
        {
            return Fix(request.ExactModel);
        }

        _writerSessions++;
        return _writerSessions > 1 && LaterReplies.TryDequeue(out string? reply)
            ? Finish($"{WriterSession}-{_writerSessions}", request.ExactModel, reply)
            : FinishFirst(request.ExactModel);
    }

    private Finished FinishFirst(string model)
    {
        Finished finished = Finish(session: WriterSession, model: model, reply: FirstReply, turns: FirstReplyTurns);
        string session = FirstLists is LaunchSurface lists
            ? MockLaunch.NameMissingLists(finished.Output, lists)
            : finished.Output;
        return AddSubagentCalls(finished with { Output = session }, SubagentPrompts, SubagentAnswer);
    }

    private static object CreateAnswer(string model, string id) =>
        new { type = "assistant", message = new { id, model } };

    private static object[] CreateSubagentCall(string id, string prompt, string answer)
    {
        object call = new { type = "tool_use", id, name = "Agent", input = new { prompt } };
        object result = new { type = "tool_result", tool_use_id = id, content = answer };
        return
        [
            new { type = "assistant", message = new { content = new[] { call } } },
            new { type = "user", message = new { content = new[] { result } } },
        ];
    }
}
