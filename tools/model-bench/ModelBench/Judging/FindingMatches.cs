using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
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

    private static readonly ModelChoice Model = new ModelChoice(Name: "fable", Level: "high");

    private readonly MatchStore _matches = new MatchStore(options.ResultsFolder);

    public async Task<MatchResult> RunAsync()
    {
        PlantedReview[] reviews = ReadPlantedReviews();
        if (reviews.Length == 0)
        {
            return new Matched(Findings: 0, UnreadableReviews: 0);
        }

        using TemporaryFolder folder = TemporaryFolder.Create("judge");
        Bench bench = new Bench(ModelId: await resolveModelAsync(Model), Folder: folder.Path);
        int matched = 0;
        int unreadable = 0;
        foreach (PlantedReview review in reviews)
        {
            string[] open =
        [
            .. review.Findings.Where(finding => !IsJudged(finding: finding, line: review.Line, model: bench.ModelId)),
        ];
            MatchResult step = open.Length == 0
                ? new Matched(Findings: 0, UnreadableReviews: 0)
                : await MatchAsync(review.Line, open, bench);
            if (step is MatchStopped stopped)
            {
                return stopped with { Findings = matched };
            }

            matched += step.Findings;
            unreadable += ((Matched)step).UnreadableReviews;
        }

        await options.Output.WriteLineAsync($"Findings judged: {matched.ToString(CultureInfo.InvariantCulture)}");
        return new Matched(Findings: matched, UnreadableReviews: unreadable);
    }

    private PlantedReview[] ReadPlantedReviews()
    {
        IReadOnlyList<ReviewResult> reviews = new ReviewStore(options.ResultsFolder).ReadAll();
        CurrentCases cases = CurrentCases.Read(files, reviews);
        List<PlantedReview> planted = [];
        foreach (ReviewResult review in reviews)
        {
            if (cases.TryFind(review, out CurrentCase? current) && current.Defect is Planted.Defect defect)
            {
                planted.Add(new PlantedReview(defect.Line, [.. JudgedReview.ListFindings(review).Distinct()]));
            }
        }

        return [.. planted.Where(review => review.Findings.Count > 0)];
    }

    private bool IsJudged(string finding, string line, string model) =>
        _matches.TryFind(finding: finding, line: line, match: out FindingMatch? match) && match.JudgeModel == model;

    private async Task<MatchResult> MatchAsync(string line, string[] findings, Bench bench)
    {
        SessionRun run = await sessions.RunAsync(CreateRequest(WritePrompt(line, findings), bench));
        SessionOutcome outcome = SessionOutcome.Of(run);
        if (outcome is not Completed completed)
        {
            await options.Output.WriteLineAsync($"Stopped: {Describe(outcome)}");
            return new MatchStopped(Describe(outcome), Findings: 0);
        }

        if (!TryReadAnswer(completed.Text, findings.Length, out IReadOnlyList<bool> answers))
        {
            await options.Output.WriteLineAsync(
                "Nothing stored, the judge's answer does not answer every finding once.");
            return new Matched(Findings: 0, UnreadableReviews: 1);
        }

        foreach ((string finding, bool isMatch) in findings.Zip(answers))
        {
            _matches.Save(new FindingMatch(
                Finding: finding,
                DefectLine: line,
                JudgeModel: bench.ModelId,
                JudgeSession: run.Transcript.SessionId,
                IsMatch: isMatch));
        }

        return new Matched(Findings: findings.Length, UnreadableReviews: 0);
    }

    private string WritePrompt(string line, string[] findings)
    {
        IEnumerable<string> numbered = findings.Select(
            (finding, index) => $"{(index + 1).ToString(CultureInfo.InvariantCulture)}. {finding}");
        string[] blocks =
        [
            File.ReadAllText(Path.Combine(files.BenchFolder, PromptFile)).TrimEnd(),
            "## The planted defect",
            line,
            "## The findings",
            string.Join('\n', numbered),
        ];
        return string.Join("\n\n", blocks);
    }

    private static bool TryReadAnswer(string answer, int count, out IReadOnlyList<bool> answers)
    {
        Match[] lines = [.. AnswerLine().Matches(answer.ReplaceLineEndings("\n")).Cast<Match>()];
        answers =
        [
            .. Enumerable.Range(1, count).SelectMany(number => lines
                .Where(line => line.Groups["number"].Value == number.ToString(CultureInfo.InvariantCulture))
                .Take(1)
                .Select(line => line.Groups["answer"].Value == "yes")),
        ];
        return lines.Length == count && answers.Count == count;
    }

    private static string Describe(SessionOutcome outcome) => outcome switch
    {
        UsageLimited limited when limited.ResetsAt == UsageLimited.UnknownReset =>
            "Usage limit. Give the same command again later.",
        UsageLimited limited => string.Create(
            CultureInfo.InvariantCulture,
            $"Usage limit until {limited.ResetsAt:u}. Give the same command again then."),
        ModelFailed failed => $"The judge's session failed: {failed.Reason}.",
        Broken broken => broken.Reason,
        _ => throw new InvalidOperationException($"Not an end of a judge's session: {outcome}"),
    };

    private SessionRequest CreateRequest(string prompt, Bench bench) => new SessionRequest(
        Folder: bench.Folder,
        TempFolder: bench.Folder,
        Model: Model,
        ExactModel: bench.ModelId,
        Role: Role.Judge,
        Prompt: prompt,
        ResumeId: "",
        TurnsLeft: 1,
        TimeLeft: options.SessionLimit,
        ExtraEnvironment: new Dictionary<string, string>(StringComparer.Ordinal),
        SettingsFile: "",
        Skills: SkillSet.None);

    [GeneratedRegex("^(?<number>[0-9]+): (?<answer>yes|no)[ \t]*$", RegexOptions.Multiline)]
    private static partial Regex AnswerLine();

    private sealed record PlantedReview(string Line, IReadOnlyList<string> Findings);

    private sealed record Bench(string ModelId, string Folder);
}

public abstract record MatchResult(int Findings);

public sealed record Matched(int Findings, int UnreadableReviews) : MatchResult(Findings);

public sealed record MatchStopped(string Reason, int Findings) : MatchResult(Findings);

public sealed record FindingMatch(
    string Finding,
    string DefectLine,
    string JudgeModel,
    string JudgeSession,
    bool IsMatch);

public sealed class MatchStore(string resultsFolder)
{
    private readonly string _folder = Path.Combine(resultsFolder, ScoreStore.FolderName, "findings");

    public bool TryFind(string finding, string line, [NotNullWhen(true)] out FindingMatch? match) =>
        JsonFile.TryRead(Locate(finding: finding, line: line), out match);

    public void Save(FindingMatch match) =>
        JsonFile.Write(Locate(finding: match.Finding, line: match.DefectLine), match);

    public IReadOnlyList<FindingMatch> ReadAll()
    {
        List<FindingMatch> matches = [];
        IEnumerable<string> found = Directory.Exists(_folder) ? Directory.GetFiles(_folder, "*.json") : [];
        foreach (string file in found.Order(StringComparer.Ordinal))
        {
            if (JsonFile.TryRead(file, out FindingMatch? match))
            {
                matches.Add(match);
            }
        }

        return matches;
    }

    private string Locate(string finding, string line) =>
        Path.Combine(_folder, CodeChange.HashText($"{finding}\n{line}") + ".json");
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

    public bool IsUnjudged => Answers.Contains(FindingAnswer.Unjudged);

    public int UnmatchedCount => Answers.Count(answer => answer == FindingAnswer.NotNamed);

    public bool IsWronglyNotClean => !IsPlanted && Review.Verdict == ReviewVerdict.NotClean;

    public bool IsFailed => Review.Reason != FailReason.None || Review.Verdict == ReviewVerdict.Unreadable;

    public static JudgedReview Of(ReviewResult review, Planted defect, IReadOnlyList<FindingMatch> matches) =>
        new JudgedReview(review, defect, [.. ListFindings(review).Select(finding => Answer(finding, defect, matches))]);

    public static IEnumerable<string> ListFindings(ReviewResult review) =>
        review.Verdict == ReviewVerdict.Unreadable
            ? []
            : ReviewFindings.Read(review.Findings)
                .Where(finding => finding.Severity != Severity.Minor)
                .Select(finding => finding.Text);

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
        IReadOnlyList<FindingMatch> matches)
    {
        List<JudgedReview> current = [];
        List<ReviewResult> outdated = [];
        foreach (ReviewResult review in reviews)
        {
            if (cases.TryFind(review, out CurrentCase? found))
            {
                current.Add(JudgedReview.Of(review, found.Defect, matches));
            }
            else
            {
                outdated.Add(review);
            }
        }

        return new JudgedReviews(current, outdated);
    }

    public static IEnumerable<string> SayNotRun(IEnumerable<JudgedReview> reviews)
    {
        ILookup<string, bool> parts = reviews
            .Select(judged => Setup.FromFolderName(judged.Review.Setup))
            .ToLookup(setup => setup.Writer.ToString(), setup => setup.UsesSkills, StringComparer.Ordinal);
        foreach (IGrouping<string, bool> model in parts.OrderBy(model => model.Key, StringComparer.Ordinal))
        {
            if (model.Distinct().Count() == 1)
            {
                yield return $"Reviews {(model.First() ? "without" : "with")} skills not run: {model.Key}";
            }
        }
    }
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

    public string WronglyNotClean
    {
        get
        {
            JudgedReview[] clean = [.. Reviews.Where(review => !review.IsPlanted)];
            return Share(number: clean.Count(review => review.IsWronglyNotClean), of: clean.Length);
        }
    }

    public int Unmatched => Reviews.Sum(review => review.UnmatchedCount);

    public int Unjudged => Reviews.Count(review => review.IsUnjudged);

    public int Failed => Reviews.Count(review => review.IsFailed);

    public IEnumerable<string> FailureNames => Reviews
        .Where(review => review.IsFailed)
        .Select(review => review.Review.Reason == FailReason.None
            ? nameof(ReviewVerdict.Unreadable)
            : review.Review.Reason.ToString());

    private static string Share(int number, int of) => string.Create(CultureInfo.InvariantCulture, $"{number}/{of}");
}

public sealed class JudgeRun(
    RepositoryFiles files,
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    TextWriter output)
{
    public async Task<ExitCode> RunAsync(RunCommand command)
    {
        ExitCode scored = await new JudgeCommand(files, sessions, resolveModelAsync, output).RunAsync(command);
        TimeSpan sessionLimit = TimeSpan.FromMinutes(command.Limits.SessionMinutes);
        JudgeOptions options = new JudgeOptions(command.ResultsFolder, sessionLimit, Random.Shared, output);
        MatchResult matched = await new FindingMatches(files, sessions, resolveModelAsync, options).RunAsync();
        return matched is Matched { UnreadableReviews: 0 } ? scored : ExitCode.Stopped;
    }
}
