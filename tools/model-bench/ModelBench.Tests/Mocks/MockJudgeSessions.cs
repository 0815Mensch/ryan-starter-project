using System.Text.RegularExpressions;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed partial class MockJudgeSessions : ISessionRunner
{
    public const string SessionId = "judge-session";

    public const string ModelId = "claude-fable-5-2";

    private readonly List<SessionRequest> _requests = [];

    public MockJudgeSessions() => Answer = prompt => Reply(ScoreByMark(prompt));

    public IReadOnlyList<SessionRequest> Requests => _requests;

    public int ReferencePoints { get; set; } = 5;

    public Func<string, ProcessOutcome> Answer { get; set; }

    public static Finished Reply(string reply) =>
        MockReviewedRun.Finish(session: SessionId, model: ModelId, reply: reply);

    public Task<SessionRun> RunAsync(SessionRequest request)
    {
        _requests.Add(request);
        return Task.FromResult(SessionRun.Read(
            request,
            MockLaunch.NameMissingLists(request, Answer(request.Prompt))));
    }

    public static IReadOnlyList<JudgedLetter> ReadLetters(string prompt) =>
    [
        .. LetteredText().Split(prompt).Skip(1).Chunk(2)
            .Select(part => new JudgedLetter(Letter: part[0], Text: part[1])),
    ];

    public string ScoreByMark(string prompt) =>
        string.Join('\n', ReadLetters(prompt).Select(change => $"{change.Letter}: {Grade(change.Text)}"));

    private int Grade(string text)
    {
        Match mark = Mark().Match(text);
        return mark.Success ? mark.Value[^1] - '0' : ReferencePoints;
    }

    [GeneratedRegex("^(?:## Change|=== Spec) ([A-Z])(?: [0-9a-f]{8} ===)?$", RegexOptions.Multiline)]
    private static partial Regex LetteredText();

    [GeneratedRegex("worth [1-5]")]
    private static partial Regex Mark();
}

internal sealed record JudgedLetter(string Letter, string Text);
