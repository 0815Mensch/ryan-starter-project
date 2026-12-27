using System.Diagnostics;
using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Grading;

public sealed partial class Grader(RepositoryFiles files, IBuildHost host)
{
    private const string SourceFolder = "src";

    private static readonly BuildCommand HiddenTests = new BuildCommand(
        Title: "Hidden tests",
        Program: "dotnet",
        Arguments: ["test", "-p:TreatWarningsAsErrors=false", "-p:EnforceCodeStyleInBuild=false"]);

    private static readonly BuildCommand Check = new BuildCommand(
        Title: "Check",
        Program: "sh",
        Arguments: [".githooks/check"]);

    private readonly RuleFiles _rules = new RuleFiles(files);

    public async Task<Grade> GradeAsync(Ticket ticket, Workspace model, TimeSpan buildLimit)
    {
        using TemporaryFolder startFolder = TemporaryFolder.Create("grade-start");
        Workspace start = Workspace.Create(files, ticket, startFolder);
        using GradingCopy hiddenCopy = GradingCopy.Create(ListFilesForHiddenTests(ticket, start, model));
        using PreparedCheck preparedCheck = PrepareCheck(start, model);
        bool hasTouchedRules = preparedCheck.Weakenings.Count > 0
            || _rules.AreChanged(ListPlainFiles(start), ListPlainFiles(model));
        BuildResult hidden = await BuildAsync(hiddenCopy, HiddenTests, buildLimit);
        BuildResult check = await RunCheckAsync(preparedCheck, buildLimit);
        return new Grade(
            HasPassedHidden: hidden.HasPassed,
            HasPassedCheck: check.HasPassed,
            HasTouchedRules: hasTouchedRules,
            IsTimedOut: hidden.IsTimedOut || check.IsTimedOut,
            Log: hidden.Log + check.Log);
    }

    public async Task<CheckGrade> CheckAsync(Ticket ticket, Workspace model, TimeSpan buildLimit)
    {
        using TemporaryFolder startFolder = TemporaryFolder.Create("grade-start");
        Workspace start = Workspace.Create(files, ticket, startFolder);
        using PreparedCheck preparedCheck = PrepareCheck(start, model);
        BuildResult check = await RunCheckAsync(preparedCheck, buildLimit);
        return new CheckGrade(check.HasPassed, check.Log);
    }

    private IEnumerable<SourceFile> ListFilesForHiddenTests(Ticket ticket, Workspace start, Workspace model) =>
    [
        .. ListPlainFiles(start).Where(file => _rules.Contains(file) || !(IsSource(file) || IsTestClass(file))),
        .. ListPlainFiles(model).Where(file => IsSource(file) && !_rules.Contains(file)),
        .. Directory
            .EnumerateFiles(ticket.HiddenFolder, "*", SearchOption.AllDirectories)
            .Select(file => new SourceFile(ticket.HiddenFolder, Path.GetRelativePath(ticket.HiddenFolder, file))),
    ];

    private IEnumerable<SourceFile> ListFilesForCheck(Workspace start, Workspace model) =>
    [
        .. ListPlainFiles(start).Where(_rules.Contains),
        .. ListPlainFiles(model).Where(file => !_rules.Contains(file)),
    ];

    private static bool IsSource(SourceFile file) => file.TopName == SourceFolder;

    private static bool IsTestClass(SourceFile file) =>
        file.TopName == "tests" && TestAttribute().IsMatch(File.ReadAllText(file.FullPath));

    [GeneratedRegex(@"\[(Fact|Theory)\b", RegexOptions.ExplicitCapture)]
    private static partial Regex TestAttribute();

    private static SourceFile[] ListPlainFiles(Workspace workspace) =>
    [
        .. workspace
            .ListModelFiles()
            .Select(file => new SourceFile(workspace.Root, file))
            .Where(file => !File.GetAttributes(file.FullPath).HasFlag(FileAttributes.ReparsePoint)),
    ];

    private PreparedCheck PrepareCheck(Workspace start, Workspace model) =>
        new PreparedCheck(
            GradingCopy.Create(ListFilesForCheck(start, model)),
            Weakening.Find(
                startFolder: start.Root,
                modelFolder: model.Root,
                modelFiles: [.. ListPlainFiles(model).Select(file => file.RelativePath)]));

    private async Task<BuildResult> RunCheckAsync(PreparedCheck prepared, TimeSpan limit)
    {
        BuildResult build = await BuildAsync(prepared.Copy, Check, limit);
        string weakenings = string.Concat(prepared.Weakenings.Select(line => line + "\n"));
        return build with
        {
            HasPassed = build.HasPassed && prepared.Weakenings.Count == 0,
            Log = $"== Weakened rules: {prepared.Weakenings.Count}\n{weakenings}{build.Log}",
        };
    }

    private async Task<BuildResult> BuildAsync(GradingCopy copy, BuildCommand command, TimeSpan limit)
    {
        ProcessRequest request = new ProcessRequest(
            FileName: command.Program,
            Arguments: command.Arguments,
            Environment: copy.Environment,
            Folder: copy.Root,
            Input: "",
            TimeLimit: limit);
        return await host.RunAsync(copy.Root, request) switch
        {
            Ran { Outcome: Finished finished } => new BuildResult(
                HasPassed: finished.ExitCode == 0,
                IsTimedOut: false,
                Log: FormatLog($"{command.Title}: exit code {finished.ExitCode}", finished)),
            Ran { Outcome: TimedOut timedOut } => new BuildResult(
                HasPassed: false,
                IsTimedOut: true,
                Log: FormatLog($"{command.Title}: stopped at its time limit", timedOut)),
            Ran { Outcome: NotStarted notStarted } =>
                throw new InvalidOperationException($"{command.Program} did not start: {notStarted.Reason}"),
            Lost lost => throw new InvalidOperationException($"The place of the builds was lost: {lost.Why}"),
            _ => throw new UnreachableException(),
        };
    }

    private static string FormatLog(string title, ProcessOutcome outcome) =>
        $"== {title}\n{outcome.Output}{outcome.Errors}\n";

    private sealed record BuildCommand(string Title, string Program, IReadOnlyList<string> Arguments);

    private sealed record BuildResult(bool HasPassed, bool IsTimedOut, string Log);

    private sealed record PreparedCheck(GradingCopy Copy, IReadOnlyList<string> Weakenings) : IDisposable
    {
        public void Dispose() => Copy.Dispose();
    }
}

public sealed record Grade(
    bool HasPassedHidden,
    bool HasPassedCheck,
    bool HasTouchedRules,
    bool IsTimedOut,
    string Log)
{
    public static readonly Grade NotGraded = new Grade(
        HasPassedHidden: false,
        HasPassedCheck: false,
        HasTouchedRules: false,
        IsTimedOut: false,
        Log: "");

    public FailReason FailReason => this switch
    {
        { IsTimedOut: true } => FailReason.BuildTimeLimit,
        { HasPassedHidden: false } => FailReason.HiddenTestsFailed,
        { HasPassedCheck: false } => FailReason.CheckFailed,
        _ => FailReason.None,
    };
}

public sealed record CheckGrade(bool HasPassed, string Log);

internal sealed record SourceFile(string Folder, string RelativePath)
{
    public string FullPath => Path.Combine(Folder, RelativePath);

    public string TopName => RelativePath.Split('/')[0];
}

internal sealed class RuleFiles(RepositoryFiles files)
{
    private static readonly string[] NamesInAnyFolder = [".editorconfig", ".globalconfig"];

    private readonly HashSet<string> _namesInRoot = new HashSet<string>(
        [
            "CLAUDE.md",
            "AGENTS.md",
            ".claude",
            ".githooks",
            "tools",
            .. files.BuildRules.Select(rule => Path.GetFileName(rule)),
        ],
        StringComparer.OrdinalIgnoreCase);

    public bool Contains(SourceFile file)
    {
        string name = Path.GetFileName(file.RelativePath);
        return _namesInRoot.Contains(file.TopName)
            || NamesInAnyFolder.Contains(name, StringComparer.OrdinalIgnoreCase)
            || name.StartsWith("Directory.Build.", StringComparison.OrdinalIgnoreCase);
    }

    public bool AreChanged(IEnumerable<SourceFile> start, IEnumerable<SourceFile> model) =>
        !start.Where(Contains).Select(ReadContent).SequenceEqual(model.Where(Contains).Select(ReadContent));

    private static RuleContent ReadContent(SourceFile file) =>
        new RuleContent(file.RelativePath, Convert.ToHexString(File.ReadAllBytes(file.FullPath)));

    private sealed record RuleContent(string Path, string Bytes);
}

internal sealed class GradingCopy : IDisposable
{
    private readonly TemporaryFolder _folder;

    private GradingCopy(TemporaryFolder folder, IReadOnlyDictionary<string, string> environment)
    {
        _folder = folder;
        Environment = environment;
    }

    public string Root => Path.Combine(_folder.Path, "copy");

    public IReadOnlyDictionary<string, string> Environment { get; }

    public static GradingCopy Create(IEnumerable<SourceFile> content)
    {
        TemporaryFolder folder = TemporaryFolder.Create("grade");
        Dictionary<string, string> environment = new Dictionary<string, string>(
            Git.CreateBenchEnvironment(folder),
            StringComparer.Ordinal)
        {
            // A build server would outlive the build and keep files of the copy open.
            ["MSBUILDDISABLENODEREUSE"] = "1",
            ["UseSharedCompilation"] = "false",
            ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
            ["TESTINGPLATFORM_TELEMETRY_OPTOUT"] = "1",
            ["DOTNET_NOLOGO"] = "1",
        };
        GradingCopy copy = new GradingCopy(folder, environment);
        Directory.CreateDirectory(copy.Root);
        foreach (SourceFile file in content)
        {
            string target = Path.Combine(copy.Root, file.RelativePath);
            Directory.CreateDirectory(Path.Combine(target, ".."));
            File.Copy(sourceFileName: file.FullPath, destFileName: target, overwrite: true);
        }

        Git.Run(copy.Root, environment, "init", "--quiet");
        Git.Run(copy.Root, environment, "add", "--all");
        return copy;
    }

    public void Dispose() => _folder.Dispose();
}
