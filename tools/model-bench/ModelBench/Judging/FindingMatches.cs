using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public sealed partial class FindingMatches(
    RepositoryFiles files,
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    JudgeOptions options)
{
    public const string PromptFile = "judge-findings.md";

    private readonly MatchStore _matches = new MatchStore(options.ResultsFolder);

    public Task<MatchResult> RunAsync() =>
        new FindingJudge(sessions, resolveModelAsync, options).RunAsync(ReadBatches(), "Findings judged");

    private static string ReadPlantedDiff(Ticket ticket, ReviewResult review, CurrentCase current)
    {
        IReadOnlyList<ReviewCase> cases = review.IsOfSpec ? SpecReviewCases.Of(ticket) : ReviewCases.Of(ticket);
        return File.ReadAllText(cases.Single(found => found.Name == current.Name.Case).Diffs[^1]);
    }

    private FindingBatch[] ReadBatches()
    {
        Ticket[] tickets = [.. Ticket.ReadAll(files.BenchFolder)];
        List<FindingBatch> batches = [];
        foreach ((ReviewResult review, CurrentCase current) in CurrentReviews.Read(files, options.ResultsFolder))
        {
            if (current.Defect is not Planted.Defect defect)
            {
                continue;
            }

            string[] findings =
                [.. JudgedReview.ListFindings(review).Concat(JudgedReview.ListMinorFindings(review)).Distinct()];
            if (findings.Length > 0)
            {
                Ticket ticket = tickets.Single(found => found.Name == review.Ticket);
                string diff = ReadPlantedDiff(ticket, review, current);
                batches.Add(new PlantedBatch(files, _matches, defect.Line, diff, findings));
            }
        }

        return [.. batches];
    }

    private sealed record PlantedBatch(
        RepositoryFiles Files,
        MatchStore Matches,
        string Line,
        string Diff,
        IReadOnlyList<string> Findings) : FindingBatch(Findings)
    {
        public override IReadOnlyList<string> Answers => ["yes", "no"];

        public override bool IsJudged(string finding, string judgeModel) =>
            Matches.TryFind(finding: finding, line: Line, match: out FindingMatch? match)
            && match.JudgeModel == judgeModel;

        public override string WriteMaterial() => string.Join(
            "\n\n",
            Files.ReadPrompt(PromptFile),
            "## The planted defect",
            Line,
            "## The diff that planted it",
            $"<planted-diff>\n{Diff.TrimEnd()}\n</planted-diff>");

        public override void Save(string finding, GivenAnswer answer, Judgement judgement) =>
            Matches.Save(new FindingMatch(
                Finding: finding,
                DefectLine: Line,
                JudgeModel: judgement.ModelId,
                JudgeSession: judgement.Session.SessionId,
                IsMatch: answer.Answer == "yes")
            {
                Reason = answer.Reason,
                LaunchSurface = judgement.Session.LaunchSurface,
            });
    }
}

internal sealed record CurrentReview(ReviewResult Review, CurrentCase Case);

internal static class CurrentReviews
{
    public static IEnumerable<CurrentReview> Read(RepositoryFiles files, string resultsFolder)
    {
        IReadOnlyList<ReviewResult> reviews =
        [
            .. new ReviewStore(resultsFolder).ReadAll(),
            .. ReviewStore.OfSpecReviews(resultsFolder).ReadAll(),
        ];
        CurrentCases cases = CurrentCases.Read(files, reviews);
        foreach (ReviewResult review in reviews)
        {
            if (cases.TryFind(review, out CurrentCase? current))
            {
                yield return new CurrentReview(review, current);
            }
        }
    }
}

public abstract record MatchResult(int Findings);

public sealed record Matched(int Findings, int UnreadableReviews) : MatchResult(Findings);

public sealed record MatchStopped(string Reason, int Findings) : MatchResult(Findings);

public sealed record FindingMatch(
    string Finding,
    string DefectLine,
    string JudgeModel,
    string JudgeSession,
    bool IsMatch)
{
    public string Reason { get; init; } = "";

    public LaunchSurface? LaunchSurface { get; init; }
}

public sealed class MatchStore(string resultsFolder)
{
    private readonly RecordStore<FindingMatch> _records = new RecordStore<FindingMatch>(resultsFolder, "findings");

    public bool TryFind(string finding, string line, [NotNullWhen(true)] out FindingMatch? match) =>
        _records.TryFind(Name(finding: finding, line: line), out match);

    public void Save(FindingMatch match) =>
        _records.Save(Name(finding: match.Finding, line: match.DefectLine), match);

    public IReadOnlyList<FindingMatch> ReadAll() => _records.ReadAll();

    private static string Name(string finding, string line) => $"{finding}\n{line}";
}

internal sealed class RecordStore<TRecord>(string resultsFolder, string name)
    where TRecord : class
{
    private readonly string _folder = Path.Combine(resultsFolder, ScoreStore.FolderName, name);

    public bool TryFind(string key, [NotNullWhen(true)] out TRecord? record) =>
        JsonFile.TryRead(Locate(key), out record);

    public void Save(string key, TRecord record) => JsonFile.Write(Locate(key), record);

    public IReadOnlyList<TRecord> ReadAll()
    {
        List<TRecord> records = [];
        IEnumerable<string> found = Directory.Exists(_folder) ? Directory.GetFiles(_folder, "*.json") : [];
        foreach (string file in found.Order(StringComparer.Ordinal))
        {
            if (JsonFile.TryRead(file, out TRecord? record))
            {
                records.Add(record);
            }
        }

        return records;
    }

    private string Locate(string key) => Path.Combine(_folder, CodeChange.HashText(key) + ".json");
}

public enum FindingAnswer
{
    Named,
    NotNamed,
    Unjudged,
}

public sealed record JudgedReview(ReviewResult Review, Planted Defect, IReadOnlyList<FindingAnswer> Answers)
{
    public bool IsPlanted => Defect is Planted.Defect;

    public bool HasFound => Answers.Contains(FindingAnswer.Named);

    public IReadOnlyList<FindingAnswer> MinorAnswers { get; init; } = [];

    public bool IsRatedTooLow =>
        MinorAnswers.Contains(FindingAnswer.Named) && Answers.All(answer => answer == FindingAnswer.NotNamed);

    public IReadOnlyList<FindingValidity> Validities { get; init; } = [];

    public IReadOnlyList<string> JudgeModels { get; init; } = [];

    public bool IsUnjudged =>
        Answers.Concat(MinorAnswers).Contains(FindingAnswer.Unjudged)
        || Validities.Contains(FindingValidity.Unchecked);

    public int UnmatchedCount => Answers.Count(answer => answer == FindingAnswer.NotNamed);

    public int InventedCount => Validities.Count(validity => validity == FindingValidity.Invented);

    public bool IsNotCleanWithValidFinding => IsNotCleanOnCleanCase && Validities.Contains(FindingValidity.Valid);

    public bool IsFalseAlarm =>
        IsNotCleanOnCleanCase
        && Validities.All(validity => validity is FindingValidity.Minor or FindingValidity.Invented);

    public bool IsRejected => !IsPlanted && (IsFailed || IsFalseAlarm);

    public bool IsFailed => Review.Reason != FailReason.None || Review.Verdict == ReviewVerdict.Unreadable;

    public string FailureName => Review.Reason == FailReason.None
        ? nameof(ReviewVerdict.Unreadable)
        : Review.Reason.ToString();

    public static JudgedReview Of(
        ReviewResult review,
        Planted defect,
        IReadOnlyList<FindingMatch> matches,
        CleanChecks checks)
    {
        string[] findings = [.. ListFindings(review)];
        return new JudgedReview(review, defect, [.. findings.Select(finding => Answer(finding, defect, matches))])
        {
            MinorAnswers = defect is Planted.Defect
                ? [.. ListMinorFindings(review).Select(finding => Answer(finding, defect, matches))]
                : [],
            Validities = defect is Planted.None
                ? [.. findings.Select(finding => checks.Find(review, finding))]
                : [],
            JudgeModels = [.. FindJudgeModels(review, defect, matches, checks)],
        };
    }

    public static IEnumerable<string> ListFindings(ReviewResult review)
    {
        IReadOnlyList<Finding> read = ReviewFindings.Read(review.Findings);
        return read.Count == 0 && IsJudgedWhole(review)
            ? [review.Findings.Trim()]
            : read.Where(finding => finding.Severity != Severity.Minor).Select(finding => finding.Text);
    }

    public static IEnumerable<string> ListMinorFindings(ReviewResult review) =>
        ReviewFindings.Read(review.Findings)
            .Where(finding => finding.Severity == Severity.Minor)
            .Select(finding => finding.Text);

    public static IReadOnlyList<string> ListUnread(ReviewResult review) =>
        IsJudgedWhole(review) && ReviewFindings.Read(review.Findings).Count == 0
            ? []
            : ReviewFindings.ListUnread(review.Findings);

    private static bool IsJudgedWhole(ReviewResult review) =>
        review.Verdict is ReviewVerdict.NotClean or ReviewVerdict.Unreadable
        && !string.IsNullOrWhiteSpace(review.Findings);

    private bool IsNotCleanOnCleanCase =>
        !IsPlanted && !IsFailed && Review.Verdict == ReviewVerdict.NotClean;

    private static IEnumerable<string> FindJudgeModels(
        ReviewResult review,
        Planted defect,
        IReadOnlyList<FindingMatch> matches,
        CleanChecks checks)
    {
        if (defect is not Planted.Defect planted)
        {
            return checks.FindJudgeModels(review, ListFindings(review));
        }

        string[] findings = [.. ListFindings(review), .. ListMinorFindings(review)];
        return matches
            .Where(match => match.DefectLine == planted.Line && findings.Contains(match.Finding))
            .Select(match => match.JudgeModel);
    }

    private static FindingAnswer Answer(string finding, Planted defect, IReadOnlyList<FindingMatch> matches)
    {
        if (defect is not Planted.Defect planted)
        {
            return FindingAnswer.NotNamed;
        }

        FindingMatch? match =
            matches.FirstOrDefault(found => found.Finding == finding && found.DefectLine == planted.Line);
        return match switch
        {
            null => FindingAnswer.Unjudged,
            { IsMatch: true } => FindingAnswer.Named,
            _ => FindingAnswer.NotNamed,
        };
    }
}

public sealed record JudgedReviews(IReadOnlyList<JudgedReview> Current, IReadOnlyList<ReviewResult> Outdated)
{
    public static JudgedReviews Of(
        IReadOnlyList<ReviewResult> reviews,
        CurrentCases cases,
        IReadOnlyList<FindingMatch> matches,
        CleanChecks checks)
    {
        List<JudgedReview> current = [];
        List<ReviewResult> outdated = [];
        foreach (ReviewResult review in reviews)
        {
            if (cases.TryFind(review, out CurrentCase? found))
            {
                current.Add(JudgedReview.Of(review, found.Defect, matches, checks));
            }
            else
            {
                outdated.Add(review);
            }
        }

        return new JudgedReviews(current, outdated);
    }

    public static IEnumerable<string> SayNotRun(IEnumerable<JudgedReview> reviews) => reviews
        .Select(judged => Setup.FromFolderName(judged.Review.Setup))
        .GroupBy(setup => setup.Writer.ToString(), StringComparer.Ordinal)
        .Where(model => !model.Any(setup => setup.UsesSkills))
        .OrderBy(model => model.Key, StringComparer.Ordinal)
        .Select(model => $"Reviews with skills not run: {model.Key}");
}

public sealed record ReviewFigures(IReadOnlyList<JudgedReview> Reviews)
{
    public string Found
    {
        get
        {
            JudgedReview[] planted = [.. Reviews.Where(review => review.IsPlanted)];
            return Share(number: planted.Count(review => review.HasFound), of: planted.Length);
        }
    }

    public string FoundRatedTooLow
    {
        get
        {
            JudgedReview[] planted = [.. Reviews.Where(review => review.IsPlanted)];
            return Share(number: planted.Count(review => review.IsRatedTooLow), of: planted.Length);
        }
    }

    public int Invented => Reviews.Sum(review => review.InventedCount);

    public string FalseAlarms => ShareOfClean(review => review.IsFalseAlarm);

    public string NotCleanWithValidFinding => ShareOfClean(review => review.IsNotCleanWithValidFinding);

    public int Unmatched => Reviews.Sum(review => review.UnmatchedCount);

    public int Unjudged => Reviews.Count(review => review.IsUnjudged);

    public int Failed => Reviews.Count(review => review.IsFailed);

    public IEnumerable<string> FailureNames => Reviews
        .Where(review => review.IsFailed)
        .Select(review => review.FailureName);

    private string ShareOfClean(Func<JudgedReview, bool> isCounted)
    {
        JudgedReview[] clean = [.. Reviews.Where(review => !review.IsPlanted)];
        return Share(number: clean.Count(isCounted), of: clean.Length);
    }

    private static string Share(int number, int of) => string.Create(CultureInfo.InvariantCulture, $"{number}/{of}");
}
