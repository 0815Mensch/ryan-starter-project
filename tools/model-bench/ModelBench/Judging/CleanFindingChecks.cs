using System.Diagnostics.CodeAnalysis;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Judging;

public sealed class CleanFindingChecks(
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
                    : new CleanChangeBatch(
                        files,
                        _checks,
                        reviewed with { Ticket = ticket.ShowingFinalSpec() },
                        review.JudgedBy,
                        findings));
            }
        }

        return [.. batches];
    }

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

        public override void Save(string finding, GivenAnswer answer, Judgement judgement) =>
            Checks.Save(new FindingCheck(
                Finding: finding,
                CaseKey: CaseKey,
                RulesHash: RulesHash,
                JudgeModel: judgement.ModelId,
                JudgeSession: judgement.Session.SessionId,
                Validity: Validities[answer.Answer])
            {
                Reason = answer.Reason,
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
        private static readonly string[] ProjectFolders = ["src/", "tests/"];

        protected override IReadOnlyList<string> WriteBesideSpec()
        {
            using TemporaryFolder folder = TemporaryFolder.Create("judge-case");
            Workspace copy = Workspace.Create(Files, Reviewed.Ticket, folder);
            ReviewCases.Of(Reviewed.Ticket).Single(found => found.Name == Reviewed.Current.Name.Case).ApplyTo(copy);
            return [Tag("change", copy.DiffFromStart()), .. ListProjectFiles(copy)];
        }

        private static IEnumerable<string> ListProjectFiles(Workspace copy) => copy
            .ListModelFiles()
            .Where(path => Array.Exists(ProjectFolders, folder => path.StartsWith(folder, StringComparison.Ordinal)))
            .Select(path => (Name: path, Full: Path.Combine(copy.Root, path)))
            .Where(file => !FileSystemEntries.IsLink(File.GetAttributes(file.Full)))
            .Select(file => ReviewRules.TagFile(file.Name, File.ReadAllText(file.Full)));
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
    public string Reason { get; init; } = "";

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

    public FindingValidity Find(ReviewResult review, string finding) =>
        FindCheck(review, finding)?.Validity ?? FindingValidity.Unchecked;

    public IEnumerable<string> FindJudgeModels(ReviewResult review, IEnumerable<string> findings) =>
        findings.Select(finding => FindCheck(review, finding)?.JudgeModel).OfType<string>();

    private FindingCheck? FindCheck(ReviewResult review, string finding) => stored.FirstOrDefault(found =>
        found.Finding == finding
        && found.CaseKey == review.Key.Ticket
        && found.RulesHash == CodeChange.HashText(review.JudgedBy));
}

public enum FindingValidity
{
    Valid,
    Minor,
    Invented,
    Unchecked,
}
