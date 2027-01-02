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
        if (startResult is not Ready ready)
        {
            return startResult;
        }

        SelfTestResult referenceResult = await JudgeReferenceAsync(ticket, copy, ready);
        SelfTestResult casesResult = referenceResult is Ready
            ? await JudgeCasesAsync(ticket, ready)
            : referenceResult;
        return casesResult is Ready ? JudgeSpecCases(ticket, ready) : casesResult;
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

    private async Task<SelfTestResult> JudgeCasesAsync(Ticket ticket, Ready ready)
    {
        if (!ReviewTickets.Includes(ticket) && !ReviewCases.HasPlanted(ticket))
        {
            return ready;
        }

        if (!ReviewCases.IsComplete(ticket))
        {
            return new NotReady("the review cases need planted-1 and planted-2, each a .diff and a .md of one line");
        }

        string specFault = FinalSpec.FindFaultOf(ticket);
        if (specFault.Length > 0)
        {
            return new NotReady($"the review cases need the finalized spec: {specFault}");
        }

        foreach (ReviewCase reviewCase in ReviewCases.Of(ticket).Where(one => one.Defect is Planted.Defect))
        {
            SelfTestResult result = await JudgeCaseAsync(ticket, reviewCase, ready);
            if (result is NotReady)
            {
                return result;
            }
        }

        return ready;
    }

    private async Task<SelfTestResult> JudgeCaseAsync(Ticket ticket, ReviewCase reviewCase, Ready ready)
    {
        using TemporaryFolder folder = TemporaryFolder.Create("self-test-case");
        Workspace copy = Workspace.Create(files, ticket, folder);
        try
        {
            reviewCase.ApplyTo(copy);
        }
        catch (InvalidOperationException exception)
        {
            return new NotReady($"case {reviewCase.Name} does not apply: {exception.Message}");
        }

        Grade grade = await _grader.GradeAsync(ticket, copy, buildLimit);
        SelfTestResult result = JudgeGrade(reviewCase, grade, ready);
        if (result is NotReady)
        {
            await log.WriteAsync(grade.Log);
        }

        return result;
    }

    private static SelfTestResult JudgeGrade(ReviewCase reviewCase, Grade grade, Ready ready)
    {
        string name = $"case {reviewCase.Name}";
        return grade switch
        {
            { IsTimedOut: true } => new NotReady($"{name} hit its time limit"),
            { HasPassedCheck: false } => new NotReady($"{name} fails the check"),
            { HasFailingHiddenTest: false } => new NotReady($"{name} fails no hidden test"),
            _ => ready,
        };
    }

    private SelfTestResult JudgeSpecCases(Ticket ticket, Ready ready)
    {
        if (!ReviewTickets.Includes(ticket) && !SpecReviewCases.HasPlanted(ticket))
        {
            return ready;
        }

        if (!File.Exists(ticket.SpecFile))
        {
            return new NotReady("the spec cases need the approved spec, spec.md");
        }

        if (!SpecReviewCases.IsComplete(ticket))
        {
            return new NotReady(
                "the spec cases need spec-planted-1 and spec-planted-2, each a .diff and a .md of one line");
        }

        foreach (ReviewCase reviewCase in SpecReviewCases.Of(ticket).Where(one => one.Defect is Planted.Defect))
        {
            SelfTestResult result = JudgeSpecCase(ticket, reviewCase, ready);
            if (result is NotReady)
            {
                return result;
            }
        }

        return ready;
    }

    private SelfTestResult JudgeSpecCase(Ticket ticket, ReviewCase reviewCase, Ready ready)
    {
        using TemporaryFolder folder = TemporaryFolder.Create("self-test-spec-case");
        Workspace copy = Workspace.Create(files, ticket, folder, spec: StartSpec.Approved);
        string specFile = Path.Combine(copy.Root, "specs", ticket.Name, "spec.md");
        string approved = File.ReadAllText(specFile);
        string name = $"spec case {reviewCase.Name}";
        try
        {
            reviewCase.ApplyTo(copy);
        }
        catch (InvalidOperationException exception)
        {
            return new NotReady($"{name} does not apply: {exception.Message}");
        }

        return File.ReadAllText(specFile) == approved
            ? new NotReady($"{name} leaves the approved spec as it is")
            : ready;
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

public static class ReviewTickets
{
    public static readonly IReadOnlyList<string> Names =
    [
        "1-1-due-day-fee",
        "1-2-search-capitals",
        "1-3-returned-tool",
        "2-1-opening-hours",
        "2-2-closed-days",
        "2-3-grace-and-cap",
        "3-1-tool-condition",
        "3-2-member-discount",
        "3-3-loan-limit",
        "4-1-reservation-queue",
        "4-2-safe-save",
        "4-3-reminders",
        "5-1-charged-twice",
        "5-2-reservations-vanish",
        "5-3-overdue-midnight",
    ];

    public static bool Includes(Ticket ticket) => Names.Contains(ticket.Name, StringComparer.Ordinal);
}
