using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Authoring;

public sealed partial class SelfTest(
    RepositoryFiles files,
    IBuildHost host,
    TimeSpan buildLimit,
    TextWriter log)
{
    public const int ReferenceRuns = 5;

    private static readonly HashSet<string> MissingMemberErrors = new HashSet<string>(
        ["CS0103", "CS0117", "CS0234", "CS0246", "CS0426", "CS1061", "CS1501", "CS1729", "CS1739", "CS7036"],
        StringComparer.Ordinal);

    private readonly Grader _grader = new Grader(files, host);

    public async Task<bool> AreReadyAsync(IReadOnlyList<Ticket> tickets)
    {
        List<SelfTestResult> results = [];
        foreach (Ticket ticket in tickets)
        {
            await log.WriteLineAsync($"Self-test of {ticket.Name}");
            SelfTestResult result = await RunAsync(ticket);
            await log.WriteLineAsync($"{ticket.Name}: {result.Summary}");
            results.Add(result);
        }

        return results.TrueForAll(result => result is Ready);
    }

    public async Task<SelfTestResult> RunAsync(Ticket ticket)
    {
        using TemporaryFolder folder = TemporaryFolder.Create("self-test");
        Workspace copy = Workspace.Create(files, ticket, folder);
        Grade start = await _grader.GradeAsync(ticket, copy, buildLimit);
        await log.WriteAsync(start.Log);
        SelfTestResult startResult = JudgeStart(start);
        return startResult is Ready ready ? await JudgeReferenceAsync(ticket, copy, ready) : startResult;
    }

    private static SelfTestResult JudgeStart(Grade start) => start switch
    {
        { IsTimedOut: true } => new NotReady("a build or test run of the start hit its time limit"),
        { HasPassedCheck: false } => new NotReady("the start fails the check"),
        { HasPassedHidden: true } => new NotReady("the hidden tests pass on the start"),
        { HasFailingHiddenTest: true } => new Ready(FailedBy.Assertion),
        _ => JudgeBuildErrors(start.HiddenLog),
    };

    private static SelfTestResult JudgeBuildErrors(string buildLog)
    {
        string[] codes =
        [
            .. ErrorCode()
                .Matches(buildLog)
                .Select(match => match.Groups["code"].Value)
                .Distinct(StringComparer.Ordinal),
        ];
        string[] others = [.. codes.Except(MissingMemberErrors, StringComparer.Ordinal)];
        return (codes.Length, others.Length) switch
        {
            (0, _) => new NotReady("the hidden tests neither failed a test nor named a compile error on the start"),
            (_, 0) => new Ready(FailedBy.MissingMember),
            _ => new NotReady($"the hidden tests do not build on the start: {string.Join(", ", others)}"),
        };
    }

    [GeneratedRegex(@"\berror (?<code>[A-Z]+\d+):", RegexOptions.ExplicitCapture)]
    private static partial Regex ErrorCode();

    private async Task<SelfTestResult> JudgeReferenceAsync(Ticket ticket, Workspace copy, Ready ready)
    {
        if (!File.Exists(ticket.ReferenceDiff))
        {
            return new NotReady("no reference");
        }

        try
        {
            copy.Apply(ticket.ReferenceDiff);
        }
        catch (InvalidOperationException exception)
        {
            return new NotReady($"the reference does not apply to the start: {exception.Message}");
        }

        foreach (int run in Enumerable.Range(1, ReferenceRuns))
        {
            Grade reference = await _grader.GradeAsync(ticket, copy, buildLimit);
            if (reference.FailReason != FailReason.None)
            {
                await log.WriteAsync(reference.Log);
                return new NotReady($"the reference failed run {run} of {ReferenceRuns}: {reference.FailReason}");
            }
        }

        return ready;
    }
}

public abstract record SelfTestResult(string Summary);

public sealed record Ready(FailedBy HiddenFailsBy)
    : SelfTestResult($"Ready, the hidden tests fail on the start by {HiddenFailsBy}");

public sealed record NotReady(string Why) : SelfTestResult($"Not ready: {Why}");

public enum FailedBy
{
    Assertion,
    MissingMember,
}
