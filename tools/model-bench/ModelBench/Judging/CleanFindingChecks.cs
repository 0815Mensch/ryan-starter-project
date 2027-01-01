using System.Diagnostics.CodeAnalysis;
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
        new FindingJudge(sessions, resolveModelAsync, options).RunAsync(ReadBatches(), "Clean-case findings checked");

    private FindingBatch[] ReadBatches()
    {
        Ticket[] tickets = [.. Ticket.ReadAll(files.BenchFolder)];
        List<FindingBatch> batches = [];
        foreach ((ReviewResult review, CurrentCase current) in CurrentReviews.Read(files, options.ResultsFolder))
        {
            if (current.Defect is not Planted.None)
            {
                continue;
            }

            string[] findings = [.. JudgedReview.ListFindings(review).Distinct()];
            if (findings.Length > 0)
            {
                Ticket ticket = tickets.Single(found => found.Name == review.Ticket);
                CleanCase reviewed = new CleanCase(ticket, current);
                batches.Add(review.IsOfSpec
                    ? new CleanSpecBatch(files, _checks, reviewed, review.JudgedBy, findings)
                    : new CleanChangeBatch(files, _checks, reviewed, review.JudgedBy, findings));
            }
        }

        return [.. batches];
    }

    [GeneratedRegex("^diff --git a/.*? b/(?<path>[^\n]*)$", RegexOptions.Multiline)]
    private static partial Regex ChangedFile();

    private sealed record CleanCase(Ticket Ticket, CurrentCase Current);

    private abstract record CleanBatch(
        RepositoryFiles Files,
        CheckStore Checks,
        CleanCase Reviewed,
        string JudgedBy,
        IReadOnlyList<string> Findings) : FindingBatch(Findings)
    {
        private static readonly Dictionary<string, FindingValidity> Validities =
            new Dictionary<string, FindingValidity>(StringComparer.Ordinal)
            {
                ["yes"] = FindingValidity.Valid,
                ["minor"] = FindingValidity.Minor,
                ["invented"] = FindingValidity.Invented,
            };

        public override IReadOnlyList<string> Answers => [.. Validities.Keys];

        private string CaseKey => Reviewed.Current.Key;

        private string RulesHash => CodeChange.HashText(JudgedBy);

        public override bool IsJudged(string finding, string judgeModel) =>
            Checks.TryFind(finding: finding, caseKey: CaseKey, rulesHash: RulesHash, out FindingCheck? check)
            && check.JudgeModel == judgeModel;

        public override string WriteMaterial()
        {
            string[] blocks =
            [
                Files.ReadPrompt(PromptFile),
                Tag("ticket", Reviewed.Ticket.Text),
                Tag("spec", Reviewed.Ticket.SpecText),
                .. WriteBesideSpec(),
                Tag("judged-by", JudgedBy),
            ];
            return string.Join("\n\n", blocks);
        }

        public override void Save(string finding, string answer, Judgement judgement) =>
            Checks.Save(new FindingCheck(
                Finding: finding,
                CaseKey: CaseKey,
                RulesHash: RulesHash,
                JudgeModel: judgement.ModelId,
                JudgeSession: judgement.Session.SessionId,
                Validity: Validities[answer])
            {
                LaunchSurface = judgement.Session.LaunchSurface,
            });

        protected abstract IReadOnlyList<string> WriteBesideSpec();

        protected static string Tag(string name, string text) => $"<{name}>\n{text.TrimEnd()}\n</{name}>";
    }

    private sealed record CleanSpecBatch(
        RepositoryFiles Files,
        CheckStore Checks,
        CleanCase Reviewed,
        string JudgedBy,
        IReadOnlyList<string> Findings) : CleanBatch(Files, Checks, Reviewed, JudgedBy, Findings)
    {
        protected override IReadOnlyList<string> WriteBesideSpec() => [Tag("left-out", SpecReview.LeftOutNote)];
    }

    private sealed record CleanChangeBatch(
        RepositoryFiles Files,
        CheckStore Checks,
        CleanCase Reviewed,
        string JudgedBy,
        IReadOnlyList<string> Findings) : CleanBatch(Files, Checks, Reviewed, JudgedBy, Findings)
    {
        protected override IReadOnlyList<string> WriteBesideSpec()
        {
            using TemporaryFolder folder = TemporaryFolder.Create("judge-case");
            Workspace copy = Workspace.Create(Files, Reviewed.Ticket, folder);
            ReviewCases.Of(Reviewed.Ticket).Single(found => found.Name == Reviewed.Current.Name.Case).ApplyTo(copy);
            string change = copy.DiffFromStart();
            return [Tag("change", change), .. ListChangedFiles(change, copy.Root)];
        }

        private static IEnumerable<string> ListChangedFiles(string change, string root) => ChangedFile()
            .Matches(change)
            .Select(match => match.Groups["path"].Value)
            .Where(path => IsFileNoLink(root, path))
            .Select(path => ReviewRules.TagFile(path, File.ReadAllText(Path.Combine(root, path))));

        private static bool IsFileNoLink(string root, string path)
        {
            string[] parts = path.Split('/');
            return File.Exists(Path.Combine(root, path))
                && Enumerable.Range(1, parts.Length).All(length => !IsLink(Path.Combine([root, .. parts[..length]])));
        }

        private static bool IsLink(string entry) => FileSystemEntries.IsLink(File.GetAttributes(entry));
    }
}

public sealed record FindingCheck(
    string Finding,
    string CaseKey,
    string RulesHash,
    string JudgeModel,
    string JudgeSession,
    FindingValidity Validity)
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

public sealed class CleanChecks(IReadOnlyList<FindingCheck> stored)
{
    public static CleanChecks None { get; } = new CleanChecks([]);

    public static CleanChecks Read(string resultsFolder) =>
        new CleanChecks(new CheckStore(resultsFolder).ReadAll());

    public FindingValidity Find(ReviewResult review, string finding)
    {
        FindingCheck? check = stored.FirstOrDefault(found =>
            found.Finding == finding
            && found.CaseKey == review.Key.Ticket
            && found.RulesHash == CodeChange.HashText(review.JudgedBy));
        return check?.Validity ?? FindingValidity.Unchecked;
    }
}

public enum FindingValidity
{
    Valid,
    Minor,
    Invented,
    Unchecked,
}
