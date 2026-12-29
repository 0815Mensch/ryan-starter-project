using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Bubblewrap;

public sealed record BubblewrapCommand(string PackageFolder)
{
    public const string PackagesInside = "/packages";

    private const string HomeInside = "/home/bench";

    private const string TemporaryFolderInside = "/tmp";

    private const string ProgramFolders = "/usr/bin:/bin";

    private static readonly string PasswordFile =
        Path.Combine(AppContext.BaseDirectory, nameof(Bubblewrap), "passwd");

    private const string StartWithFilter = "exec \"$@\" 3< <(printf \"$0\")";

    private static readonly string[] Isolation =
    [
        "--seccomp", "3",
        "--unshare-all",
        "--unshare-user",
        "--disable-userns",
        "--die-with-parent",
        "--new-session",
        "--cap-drop", "ALL",
        "--uid", "1000",
        "--gid", "1000",
        "--hostname", "bench",
        "--clearenv",
    ];

    private static readonly string[] SystemFolders =
    [
        "--ro-bind", "/usr", "/usr",
        "--symlink", "usr/bin", "/bin",
        "--symlink", "usr/lib", "/lib",
        "--symlink", "usr/lib64", "/lib64",
        "--symlink", "usr/sbin", "/sbin",
        "--proc", "/proc",
        "--dev", "/dev",
        "--tmpfs", TemporaryFolderInside,
        "--tmpfs", HomeInside,
        "--ro-bind", PasswordFile, "/etc/passwd",
        "--ro-bind-try", "/etc/alternatives", "/etc/alternatives",
    ];

    private static readonly string[] KeyLists = ["/proc/keys", "/proc/key-users"];

    private static readonly string[] ReadOnlyFolders =
    [
        "--remount-ro", "/proc",
        "--remount-ro", "/dev",
        "--remount-ro", "/",
    ];

    private static readonly Dictionary<string, string> OwnVariables = new Dictionary<string, string>(
        DotNetSwitches.All.Concat(ClaudeCommand.TemporaryFolderVariables.Select(
            name => KeyValuePair.Create(name, TemporaryFolderInside))),
        StringComparer.Ordinal)
    {
        ["PATH"] = ProgramFolders,
        ["HOME"] = HomeInside,
        ["LANG"] = "C.UTF-8",
        ["NUGET_PACKAGES"] = PackagesInside,
        ["NuGetAudit"] = "false",
    };

    public IReadOnlyList<string> ListWords(string copy, IReadOnlyDictionary<string, string> variables)
    {
        string workFolder = Path.GetFullPath(Path.Combine(copy, ".."));
        string gitFolder = Path.Combine(copy, ".git");
        return
        [
            "bash", "-c", StartWithFilter, SystemCallFilter.FormatForPrintf(),
            "env", "-i", $"PATH={ProgramFolders}", "bwrap",
            .. Isolation,
            .. SystemFolders,
            "--ro-bind", PackageFolder, PackagesInside,
            .. Git.ListSettingsFiles(workFolder).SelectMany(file => new[] { "--ro-bind", file, file }),
            "--bind", copy, copy,
            "--ro-bind", gitFolder, gitFolder,
            .. KeyLists.Where(File.Exists).SelectMany(list => new[] { "--ro-bind", "/dev/null", list }),
            .. ReadOnlyFolders,
            "--chdir", copy,
            .. ListVariables(variables).SelectMany(variable => new[] { "--setenv", variable.Key, variable.Value }),
            "--",
        ];
    }

    public static Task<ProcessOutcome> RunAsync(IReadOnlyList<string> words, ProcessRequest command)
    {
        ProcessRequest wrapped = command with
        {
            FileName = words[0],
            Arguments = [.. words.Skip(1), command.FileName, .. command.Arguments],
            Environment = new Dictionary<string, string>(),
        };
        return RunOnThreadThatLivesAsLongAsync(wrapped);
    }

    private static IEnumerable<KeyValuePair<string, string>> ListVariables(
        IReadOnlyDictionary<string, string> given) =>
        given.Where(variable => !OwnVariables.ContainsKey(variable.Key)).Concat(OwnVariables);

    // --die-with-parent ends the sandbox with the thread that started it, and an idle pool thread ends early.
    private static Task<ProcessOutcome> RunOnThreadThatLivesAsLongAsync(ProcessRequest request) =>
        Task.Factory.StartNew(
            () => ProcessRunner.RunAsync(request).GetAwaiter().GetResult(),
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);
}
