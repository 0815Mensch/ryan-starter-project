using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Bubblewrap;

public sealed record BubblewrapCommand(string PackageFolder)
{
    public const string PackagesInside = "/packages";

    private const string HomeInside = "/home/bench";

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
        "--tmpfs", SharedFolders.EmptiedTemporaryFolder,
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
        DotNetSwitches.All,
        StringComparer.Ordinal)
    {
        ["PATH"] = ProgramFolders,
        ["HOME"] = HomeInside,
        ["LANG"] = "C.UTF-8",
        ["NUGET_PACKAGES"] = PackagesInside,
        ["NuGetAudit"] = "false",
    };

    public IReadOnlyList<string> ListWords(SharedFolders folders, IReadOnlyDictionary<string, string> variables)
    {
        string workFolder = Path.GetFullPath(Path.Combine(folders.Copy, ".."));
        return
        [
            "bash", "-c", StartWithFilter, SystemCallFilter.FormatForPrintf(folders.Links),
            "env", "-i", $"PATH={ProgramFolders}", "bwrap",
            .. Isolation,
            .. SystemFolders,
            "--ro-bind", PackageFolder, PackagesInside,
            .. Git.ListSettingsFiles(workFolder).SelectMany(file => new[] { "--ro-bind", file, file }),
            .. folders.Writable.SelectMany(path => new[] { "--bind", folders.SourceOf(path), path }),
            .. folders.Protected.SelectMany(path => new[] { "--ro-bind", path, path }),
            .. KeyLists.Where(File.Exists).SelectMany(list => new[] { "--ro-bind", "/dev/null", list }),
            .. ReadOnlyFolders,
            "--chdir", folders.Copy,
            .. ListVariables(folders, variables)
                .SelectMany(variable => new[] { "--setenv", variable.Key, variable.Value }),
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

    private static Dictionary<string, string> ListVariables(
        SharedFolders folders,
        IReadOnlyDictionary<string, string> given)
    {
        IEnumerable<KeyValuePair<string, string>> temporary = ClaudeCommand.TemporaryFolderVariables
            .Select(name => KeyValuePair.Create(name, folders.TemporaryFolder));
        Dictionary<string, string> variables = new Dictionary<string, string>(given, StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> own in OwnVariables.Concat(temporary))
        {
            variables[own.Key] = own.Value;
        }

        return variables;
    }

    // --die-with-parent ends the sandbox with the thread that started it, and an idle pool thread ends early.
    private static Task<ProcessOutcome> RunOnThreadThatLivesAsLongAsync(ProcessRequest request) =>
        Task.Factory.StartNew(
            () => ProcessRunner.RunAsync(request).GetAwaiter().GetResult(),
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);
}
