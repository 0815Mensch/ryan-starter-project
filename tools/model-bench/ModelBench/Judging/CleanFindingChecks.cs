using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public sealed partial class CleanFindingChecks(
    RepositoryFiles files,
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    JudgeOptions options)
{
    public const string PromptFile = "judge-clean-findings.md";

    private readonly CheckStore _checks = new CheckStore(options.ResultsFolder);

    public Task<MatchResult> RunAsync() =>
        new YesNoJudge(sessions, resolveModelAsync, options).RunAsync(ReadBatches(), "Clean-case findings checked");

    private YesNoBatch[] ReadBatches()
    {
        IReadOnlyList<ReviewResult> reviews = new ReviewStore(options.ResultsFolder).ReadAll();
        CurrentCases cases = CurrentCases.Read(files, reviews);
        ReviewRules rules = new ReviewRules(files);
        Ticket[] tickets = [.. Ticket.ReadAll(files.BenchFolder)];
        List<YesNoBatch> batches = [];
        foreach (ReviewResult review in reviews)
        {
            if (!cases.TryFind(review, out CurrentCase? current) || current.Defect is not Planted.None)
            {
                continue;
            }

            string[] findings = [.. JudgedReview.ListFindings(review).Distinct()];
            if (findings.Length > 0)
            {
                Ticket ticket = tickets.Single(found => found.Name == review.Ticket);
                CleanCase reviewed = new CleanCase(ticket, current);
                batches.Add(new CleanBatch(files, _checks, reviewed, rules.TextOf(review.Setup), findings));
            }
        }

        return [.. batches];
    }

    [GeneratedRegex("^diff --git a/.*? b/(?<path>[^\n]*)$", RegexOptions.Multiline)]
    private static partial Regex ChangedFile();

    private sealed record CleanCase(Ticket Ticket, CurrentCase Current);

    private sealed record CleanBatch(
        RepositoryFiles Files,
        CheckStore Checks,
        CleanCase Reviewed,
        string JudgedBy,
        IReadOnlyList<string> Findings) : YesNoBatch(Findings)
    {
        private string CaseKey => Reviewed.Current.Key;

        private string RulesHash => CodeChange.HashText(JudgedBy);

        public override bool IsJudged(string finding, string judgeModel) =>
            Checks.TryFind(finding: finding, caseKey: CaseKey, rulesHash: RulesHash, out FindingCheck? check)
            && check.JudgeModel == judgeModel;

        public override string WriteMaterial()
        {
            using TemporaryFolder folder = TemporaryFolder.Create("judge-case");
            Workspace copy = Workspace.Create(Files, Reviewed.Ticket, folder);
            ReviewCases.Of(Reviewed.Ticket).Single(found => found.Name == Reviewed.Current.Name.Case).ApplyTo(copy);
            string change = copy.DiffFromStart();
            string[] blocks =
            [
                Files.ReadPrompt(PromptFile),
                Tag("ticket", Reviewed.Ticket.Text),
                Tag("spec", Reviewed.Ticket.SpecText),
                Tag("change", change),
                .. ListChangedFiles(change, copy.Root),
                Tag("judged-by", JudgedBy),
            ];
            return string.Join("\n\n", blocks);
        }

        public override void Save(string finding, bool isYes, Judgement judgement) =>
            Checks.Save(new FindingCheck(
                Finding: finding,
                CaseKey: CaseKey,
                RulesHash: RulesHash,
                JudgeModel: judgement.ModelId,
                JudgeSession: judgement.Session.SessionId,
                IsValid: isYes)
            {
                LaunchSurface = judgement.Session.LaunchSurface,
            });

        private static IEnumerable<string> ListChangedFiles(string change, string root) => ChangedFile()
            .Matches(change)
            .Select(match => match.Groups["path"].Value)
            .Where(path => IsFileNoLink(root, path))
            .Select(path => ReviewRules.TagFile(path, File.ReadAllText(Path.Combine(root, path))));

        // A link as any part of the path leads out of the copy.
        private static bool IsFileNoLink(string root, string path)
        {
            string[] parts = path.Split('/');
            return File.Exists(Path.Combine(root, path))
                && Enumerable.Range(1, parts.Length).All(length => !IsLink(Path.Combine([root, .. parts[..length]])));
        }

        private static bool IsLink(string entry) => FileSystemEntries.IsLink(File.GetAttributes(entry));

        private static string Tag(string name, string text) => $"<{name}>\n{text.TrimEnd()}\n</{name}>";
    }
}

internal abstract record YesNoBatch(IReadOnlyList<string> Findings)
{
    public abstract bool IsJudged(string finding, string judgeModel);

    public abstract string WriteMaterial();

    public abstract void Save(string finding, bool isYes, Judgement judgement);
}

internal sealed partial class YesNoJudge(
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    JudgeOptions options)
{
    public async Task<MatchResult> RunAsync(IReadOnlyList<YesNoBatch> batches, string counted)
    {
        if (batches.Count == 0)
        {
            return new Matched(Findings: 0, UnreadableReviews: 0);
        }

        using TemporaryFolder folder = TemporaryFolder.Create("judge");
        JudgeBench bench = await JudgeSession.CreateBenchAsync(resolveModelAsync, folder.Path);
        int judged = 0;
        int unreadable = 0;
        foreach (YesNoBatch batch in batches)
        {
            string[] open = [.. batch.Findings.Where(finding => !batch.IsJudged(finding, bench.ModelId))];
            MatchResult step = open.Length == 0
                ? new Matched(Findings: 0, UnreadableReviews: 0)
                : await AskAsync(batch, open, bench);
            if (step is MatchStopped stopped)
            {
                return stopped with { Findings = judged };
            }

            judged += step.Findings;
            unreadable += ((Matched)step).UnreadableReviews;
        }

        await options.Output.WriteLineAsync($"{counted}: {judged.ToString(CultureInfo.InvariantCulture)}");
        return new Matched(Findings: judged, UnreadableReviews: unreadable);
    }

    private async Task<MatchResult> AskAsync(YesNoBatch batch, string[] findings, JudgeBench bench)
    {
        IEnumerable<string> numbered = findings.Select(
            (finding, index) => $"{(index + 1).ToString(CultureInfo.InvariantCulture)}. {finding}");
        string prompt = string.Join(
            "\n\n",
            batch.WriteMaterial(),
            "## The findings",
            string.Join('\n', numbered));
        SessionRun run = await sessions.RunAsync(JudgeSession.CreateRequest(prompt, bench, options.SessionLimit));
        SessionOutcome outcome = run.Outcome;
        if (outcome is not Completed completed)
        {
            string reason = JudgeSession.Describe(outcome);
            await options.Output.WriteLineAsync($"Stopped: {reason}");
            return new MatchStopped(reason, Findings: 0);
        }

        if (!TryReadAnswer(completed.Text, findings.Length, out IReadOnlyList<bool> answers))
        {
            await options.Output.WriteLineAsync(
                "Nothing stored, the judge's answer does not answer every finding once.");
            return new Matched(Findings: 0, UnreadableReviews: 1);
        }

        Judgement judgement = new Judgement(bench.ModelId, run.Transcript);
        foreach ((string finding, bool isYes) in findings.Zip(answers))
        {
            batch.Save(finding, isYes, judgement);
        }

        return new Matched(Findings: findings.Length, UnreadableReviews: 0);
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

    [GeneratedRegex("^(?<number>[0-9]+): (?<answer>yes|no)[ \t]*$", RegexOptions.Multiline)]
    private static partial Regex AnswerLine();
}

public sealed class ReviewRules(RepositoryFiles files)
{
    private const string BenchPrompt = "review.md";

    private static readonly string[] SkillFiles =
    [
        ".claude/skills/review-pass/SKILL.md",
        ".claude/skills/review-pass/kinds.md",
        ".claude/skills/coding-guidelines/SKILL.md",
        ".claude/skills/coding-guidelines/clean-csharp.md",
        ".claude/skills/coding-guidelines/clean-shell.md",
        ".claude/skills/coding-guidelines/clean-python.md",
        ".claude/skills/writing-code-well/SKILL.md",
        ".claude/skills/spec-driven-development/SKILL.md",
        ".claude/skills/reviewing-work/SKILL.md",
    ];

    private readonly Lazy<string> _withoutSkills = new Lazy<string>(() => files.ReadPrompt(BenchPrompt));

    private readonly Lazy<string> _withSkills = new Lazy<string>(() => string.Join(
        "\n\n",
        SkillFiles.Select(file => TagFile(file, File.ReadAllText(Path.Combine(files.Root, file))))));

    public string TextOf(string setup) =>
        Setup.FromFolderName(setup).UsesSkills ? _withSkills.Value : _withoutSkills.Value;

    public static string TagFile(string path, string text) =>
        $"<file path=\"{path}\">\n{text.ReplaceLineEndings("\n").TrimEnd()}\n</file>";
}

public sealed record FindingCheck(
    string Finding,
    string CaseKey,
    string RulesHash,
    string JudgeModel,
    string JudgeSession,
    bool IsValid)
{
    public LaunchSurface? LaunchSurface { get; init; }
}

public sealed class CheckStore(string resultsFolder)
{
    private readonly RecordStore<FindingCheck> _records =
        new RecordStore<FindingCheck>(resultsFolder, "clean-findings");

    public bool TryFind(
        string finding,
        string caseKey,
        string rulesHash,
        [NotNullWhen(true)] out FindingCheck? check) =>
        _records.TryFind(Name(finding, caseKey, rulesHash), out check);

    public void Save(FindingCheck check) =>
        _records.Save(Name(check.Finding, check.CaseKey, check.RulesHash), check);

    public IReadOnlyList<FindingCheck> ReadAll() => _records.ReadAll();

    private static string Name(string finding, string caseKey, string rulesHash) =>
        $"{finding}\n{caseKey}\n{rulesHash}";
}

public sealed class CleanChecks(IReadOnlyList<FindingCheck> stored, Func<string, string> readRules)
{
    public static CleanChecks None { get; } = new CleanChecks([], _ => "");

    public static CleanChecks Read(RepositoryFiles files, string resultsFolder) =>
        new CleanChecks(new CheckStore(resultsFolder).ReadAll(), new ReviewRules(files).TextOf);

    public FindingValidity Find(ReviewResult review, string finding)
    {
        FindingCheck? check = stored.FirstOrDefault(found =>
            found.Finding == finding
            && found.CaseKey == review.Key.Ticket
            && found.RulesHash == CodeChange.HashText(readRules(review.Setup)));
        return check switch
        {
            null => FindingValidity.Unchecked,
            { IsValid: true } => FindingValidity.Valid,
            _ => FindingValidity.Invalid,
        };
    }
}

public enum FindingValidity
{
    Valid,
    Invalid,
    Unchecked,
}
