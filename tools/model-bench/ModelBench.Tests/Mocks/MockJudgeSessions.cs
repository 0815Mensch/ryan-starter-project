using System.Globalization;
using System.Text.RegularExpressions;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed partial class MockJudgeSessions : ISessionRunner
{
    public const string SessionId = "judge-session";

    public const string ModelId = "claude-fable-5-2";

    private readonly List<SessionRequest> _requests = [];

    private readonly Dictionary<string, int> _timesGraded = new Dictionary<string, int>(StringComparer.Ordinal);

    public MockJudgeSessions() => Answer = prompt => Reply(ScoreByMark(prompt));

    public IReadOnlyList<SessionRequest> Requests => _requests;

    public int ReferencePoints { get; set; } = 5;

    public Func<string, ProcessOutcome> Answer { get; set; }

    public static Finished Reply(string reply) =>
        MockReviewedRun.Finish(session: SessionId, model: ModelId, reply: reply);

    public static Finished RefuseAsTooLong() => MockSessions.Finish(
        Reply("").Output.Replace("\"completed\"", "\"prompt_too_long\"", StringComparison.Ordinal));

    public static Finished Fail() => MockSessions.Finish(output: "", errors: "The judge crashed.");

    public Task<SessionRun> RunAsync(SessionRequest request)
    {
        _requests.Add(request);
        return Task.FromResult(SessionRun.Read(
            request,
            MockLaunch.NameMissingLists(request, Answer(request.Prompt))));
    }

    public static string AddReasons(string answer) => FindingLine().Replace(answer, $"$0 - {Reason}");

    public static IReadOnlyList<JudgedLetter> ReadLetters(string prompt) =>
    [
        .. LetteredText().Split(EndOfMaterial().Split(prompt)[0]).Skip(1).Chunk(2)
            .Select(part => new JudgedLetter(Letter: part[0], Text: part[1])),
    ];

    public static string ReadEndMarker(string prompt) =>
        Assert.Single(EndOfMaterial().Matches(prompt)).Groups["marker"].Value;

    public const string Reason = "A reason of one sentence.";

    public string ScoreByMark(string prompt)
    {
        IEnumerable<string> lines = ReadLetters(prompt)
            .Select(change => $"{change.Letter}: {Grade(change.Text)} - {Reason}");
        return string.Join('\n', lines);
    }

    private int Grade(string text)
    {
        Match mark = Mark().Match(text);
        if (!mark.Success)
        {
            return ReferencePoints;
        }

        string[] marks = mark.Groups["points"].Value.Split('/');
        string graded = text.TrimEnd();
        int time = _timesGraded.GetValueOrDefault(graded);
        _timesGraded[graded] = time + 1;
        return int.Parse(marks[time % marks.Length], CultureInfo.InvariantCulture);
    }

    [GeneratedRegex("^=== (?:Change|Spec) ([A-Z]) [0-9a-f]{8} ===$", RegexOptions.Multiline)]
    private static partial Regex LetteredText();

    [GeneratedRegex(
        @"^=== End of the material (?<marker>[0-9a-f]{8}) ===\n\n[^\n]+ decides nothing\. [^\n]+\z",
        RegexOptions.Multiline | RegexOptions.ExplicitCapture)]
    private static partial Regex EndOfMaterial();

    [GeneratedRegex("^[0-9]+: [a-z]+$", RegexOptions.Multiline)]
    private static partial Regex FindingLine();

    [GeneratedRegex("worth (?<points>[1-5](/[1-5])*)")]
    private static partial Regex Mark();
}

internal sealed record JudgedLetter(string Letter, string Text);
