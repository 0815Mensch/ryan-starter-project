using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Sessions;
using SandboxLeftException = ModelBench.Sandbox.SandboxLeftException;

namespace ModelBench.Grading;

public sealed partial class Grader(RepositoryFiles files, IBuildHost host)
{
    private const string SourceFolder = "src";

    private const int TestsFailedExitCode = 2; // Microsoft.Testing.Platform: a test ran and failed.

    private static readonly BuildCommand HiddenTests = new BuildCommand(
        Title: "Hidden tests",
        Program: "dotnet",
        Arguments: ["test", "-p:TreatWarningsAsErrors=false", "-p:EnforceCodeStyleInBuild=false"]);

    private static readonly BuildCommand Check = new BuildCommand(
        Title: "Check",
        Program: "sh",
        Arguments: [".githooks/check"]);

    private readonly RuleFiles _rules = new RuleFiles(files);

    public DiskSpace Disk { get; init; } = DiskSpace.OfTemporaryFolder;

    public async Task<Grade> GradeAsync(Ticket ticket, Workspace model, TimeSpan buildLimit)
    {
        Submission work = ReadSubmission(ticket, model);
        SourceFile[] hiddenFiles = [.. ListFilesForHiddenTests(ticket, work)];
        Task<BuildResult> hiddenBuild = BuildAsync(hiddenFiles, HiddenTests, buildLimit);
        Task<BuildResult> checkBuild = RunCheckAsync(work, buildLimit);
        Task bothBuilds = Task.WhenAll(hiddenBuild, checkBuild);
        await Task.WhenAny(bothBuilds);
        SandboxLeftException.ThrowIfAnyIn(bothBuilds.Exception);
        await bothBuilds;
        BuildResult hidden = await hiddenBuild;
        BuildResult check = await checkBuild;
        return new Grade(
            HasPassedHidden: hidden.HasPassed,
            HasPassedCheck: check.HasPassed,
            HasTouchedRules: work.Weakenings.Count > 0 || _rules.AreChanged(work.Start, work.Model),
            IsTimedOut: hidden.IsTimedOut || check.IsTimedOut,
            Log: hidden.Log + check.Log + FormatWarnings([hidden.Warning, check.Warning]))
        {
            HasFailingHiddenTest = hidden.HasFailingTest,
            HiddenLog = hidden.Log,
        };
    }

    public async Task<CheckGrade> CheckAsync(Ticket ticket, Workspace model, TimeSpan buildLimit)
    {
        BuildResult check = await RunCheckAsync(ReadSubmission(ticket, model), buildLimit);
        return new CheckGrade(check.HasPassed, check.Log);
    }

    private Submission ReadSubmission(Ticket ticket, Workspace model)
    {
        using TemporaryFolder startFolder = TemporaryFolder.Create("grade-start");
        Workspace start = Workspace.CreateToCompare(files, ticket, startFolder, comparedWith: model.Kind);
        SourceFile[] modelFiles = ReadPlainFiles(model);
        IReadOnlyList<string> weakenings = Weakening.Find(
            startFolder: start.Root,
            modelFolder: model.Root,
            modelFiles: [.. modelFiles.Select(file => file.RelativePath)]);
        return new Submission(ReadPlainFiles(start), modelFiles, weakenings);
    }

    private IEnumerable<SourceFile> ListFilesForHiddenTests(Ticket ticket, Submission work) =>
    [
        .. work.Start.Where(file => _rules.Contains(file) || !(IsSource(file) || IsTestClass(file))),
        .. work.Model.Where(file => IsSource(file) && !_rules.Contains(file)),
        .. Directory
            .EnumerateFiles(ticket.HiddenFolder, "*", SearchOption.AllDirectories)
            .Select(file => SourceFile.Read(ticket.HiddenFolder, Path.GetRelativePath(ticket.HiddenFolder, file))),
    ];

    private IEnumerable<SourceFile> ListFilesForCheck(Submission work) =>
    [
        .. work.Start.Where(_rules.Contains),
        .. work.Model.Where(file => !_rules.Contains(file)),
    ];

    private static bool IsSource(SourceFile file) =>
        string.Equals(file.TopName, SourceFolder, StringComparison.OrdinalIgnoreCase);

    private static bool IsTestClass(SourceFile file) =>
        file.TopName == "tests" && TestAttribute().IsMatch(Encoding.UTF8.GetString(file.Content));

    [GeneratedRegex(@"\[(Fact|Theory)\b", RegexOptions.ExplicitCapture)]
    private static partial Regex TestAttribute();

    private static SourceFile[] ReadPlainFiles(Workspace workspace) =>
    [
        .. workspace
            .ListModelFiles()
            .Where(file => !FileSystemEntries.IsLink(File.GetAttributes(Path.Combine(workspace.Root, file))))
            .Select(file => SourceFile.Read(workspace.Root, file)),
    ];

    private async Task<BuildResult> RunCheckAsync(Submission work, TimeSpan limit)
    {
        BuildResult build = await BuildAsync(ListFilesForCheck(work), Check, limit);
        string weakenings = string.Concat(work.Weakenings.Select(line => line + "\n"));
        return build with
        {
            HasPassed = build.HasPassed && work.Weakenings.Count == 0,
            Log = $"== Weakened rules: {work.Weakenings.Count}\n{weakenings}{build.Log}",
        };
    }

    private async Task<BuildResult> BuildAsync(IEnumerable<SourceFile> content, BuildCommand command, TimeSpan limit)
    {
        Disk.ThrowIfBelowFloor();
        using GradingCopy copy = GradingCopy.Create(content);
        ProcessRequest request = CreateRequest(command, copy, limit);
        return await host.RunAsync(copy.Root, request) switch
        {
            Ran { Outcome: Finished finished } ran => new BuildResult(
                HasPassed: finished.ExitCode == 0,
                IsTimedOut: false,
                HasFailingTest: finished.ExitCode == TestsFailedExitCode,
                Log: FormatLog($"{command.Title}: exit code {finished.ExitCode}", finished),
                Warning: ran.Warning),
            Ran { Outcome: TimedOut timedOut } ran => new BuildResult(
                HasPassed: false,
                IsTimedOut: true,
                HasFailingTest: false,
                Log: FormatLog($"{command.Title}: stopped at its time limit", timedOut),
                Warning: ran.Warning),
            Ran { Outcome: OverOutputLimit or FilledDisk } ran => DescribeStopped(command, ran),
            Ran { Outcome: NotStarted notStarted } =>
                throw new InvalidOperationException($"{command.Program} did not start: {notStarted.Reason}"),
            Lost lost => throw new InvalidOperationException($"The place of the builds was lost: {lost.Why}"),
            _ => throw new UnreachableException(),
        };
    }

    private ProcessRequest CreateRequest(BuildCommand command, GradingCopy copy, TimeSpan limit) =>
        new ProcessRequest(
            FileName: command.Program,
            Arguments: command.Arguments,
            Environment: copy.Environment,
            Folder: copy.Root,
            Input: "",
            TimeLimit: limit)
        {
            Disk = Disk,
        };

    private static BuildResult DescribeStopped(BuildCommand command, Ran ran)
    {
        string limit = ran.Outcome is FilledDisk ? "below the floor of free disk space" : "at the output cap";
        return new BuildResult(
            HasPassed: false,
            IsTimedOut: false,
            HasFailingTest: false,
            Log: FormatLog($"{command.Title}: stopped {limit}", ran.Outcome),
            Warning: ran.Warning);
    }

    private static string FormatLog(string title, ProcessOutcome outcome) =>
        $"== {title}\n{outcome.Output}{outcome.Errors}\n";

    private static string FormatWarnings(IEnumerable<string> warnings) =>
        string.Concat(warnings.Where(warning => warning.Length > 0).Select(warning => $"== Warning: {warning}\n"));

    private sealed record BuildCommand(string Title, string Program, IReadOnlyList<string> Arguments);

    private sealed record BuildResult(
        bool HasPassed,
        bool IsTimedOut,
        bool HasFailingTest,
        string Log,
        string Warning = "");

    private sealed record Submission(
        IReadOnlyList<SourceFile> Start,
        IReadOnlyList<SourceFile> Model,
        IReadOnlyList<string> Weakenings);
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

    public bool HasFailingHiddenTest { get; init; }

    public string HiddenLog { get; init; } = "";

    public FailReason FailReason => this switch
    {
        { IsTimedOut: true } => FailReason.BuildTimeLimit,
        { HasPassedHidden: false } => FailReason.HiddenTestsFailed,
        { HasPassedCheck: false } => FailReason.CheckFailed,
        _ => FailReason.None,
    };
}

public sealed record CheckGrade(bool HasPassed, string Log);

internal sealed record SourceFile(string RelativePath, byte[] Content)
{
    public string TopName => RelativePath.Split('/')[0];

    public static SourceFile Read(string folder, string relativePath) =>
        new SourceFile(relativePath, File.ReadAllBytes(Path.Combine(folder, relativePath)));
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
        new RuleContent(file.RelativePath, Convert.ToHexString(file.Content));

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
        Dictionary<string, string> environment = CreateEnvironment(folder);
        GradingCopy copy = new GradingCopy(folder, environment);
        Directory.CreateDirectory(copy.Root);
        foreach (SourceFile file in content)
        {
            string target = Path.Combine(copy.Root, file.RelativePath);
            Directory.CreateDirectory(Path.Combine(target, ".."));
            File.WriteAllBytes(target, file.Content);
        }

        Git.Run(copy.Root, environment, "init", "--quiet");
        Git.Run(copy.Root, environment, "add", "--all");
        return copy;
    }

    public void Dispose() => _folder.Dispose();

    private static Dictionary<string, string> CreateEnvironment(TemporaryFolder folder)
    {
        Dictionary<string, string> environment = new Dictionary<string, string>(
            Git.CreateBenchEnvironment(folder).Concat(DotNetSwitches.All),
            StringComparer.Ordinal);
        string temporaryFiles = Directory.CreateDirectory(Path.Combine(folder.Path, "temporary")).FullName;
        foreach (string name in ClaudeCommand.TemporaryFolderVariables)
        {
            environment[name] = temporaryFiles;
        }

        return environment;
    }
}
