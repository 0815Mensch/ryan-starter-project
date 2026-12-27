using System.Text;

namespace ModelBench.Copies;

public sealed class Workspace
{
    private const int FilesPerGitCall = 50; // Windows limits the length of a command line.

    private static readonly string[] LeftOut = ["bin", "obj", ".git"];

    private static readonly string[] RulesTakenFromParentFolders =
    [
        ".git",
        ".globalconfig",
        "Directory.Build.rsp",
        "Directory.Build.props",
        "Directory.Build.targets",
        "Directory.Solution.props",
        "Directory.Solution.targets",
        "Directory.Packages.props",
        ".editorconfig",
        "global.json",
        "nuget.config",
        "NuGet.config",
        "NuGet.Config",
    ];

    private readonly RepositoryFiles _files;

    private readonly Ticket _ticket;

    private Workspace(RepositoryFiles files, Ticket ticket, string workFolder, string startTree)
    {
        _files = files;
        _ticket = ticket;
        WorkFolder = workFolder;
        StartTree = startTree;
    }

    public string WorkFolder { get; }

    public string Root => LocateCopyFolder(WorkFolder);

    public string TempFolder => Path.Combine(WorkFolder, "tmp");

    public string StartTree { get; }

    public static Workspace Create(RepositoryFiles files, Ticket ticket, TemporaryFolder workFolder)
    {
        ThrowIfOtherRulesApply(workFolder.Path);
        string startTree = CommitStart(files, ticket, workFolder);
        Workspace workspace = new Workspace(files, ticket, workFolder: workFolder.Path, startTree: startTree);
        Directory.CreateDirectory(workspace.TempFolder);
        return workspace;
    }

    public IReadOnlyList<string> ListModelFiles() => ListFiles(Root);

    public void Apply(string diffFile)
    {
        using TemporaryFolder applyFolder = TemporaryFolder.Create("apply");
        ApplyDiff(
            diffFile: diffFile,
            root: Root,
            scratchFolder: applyFolder.Path,
            environment: Git.CreateBenchEnvironment(applyFolder));
    }

    public string DiffFromStart()
    {
        using TemporaryFolder diffFolder = TemporaryFolder.Create("diff");
        if (CommitStart(_files, _ticket, diffFolder) != StartTree)
        {
            throw new InvalidOperationException($"The start of {_ticket.Name} changed since the copy was made.");
        }

        Dictionary<string, string> environment = new Dictionary<string, string>(
            Git.CreateBenchEnvironment(diffFolder),
            StringComparer.Ordinal);
        environment["GIT_DIR"] = Path.Combine(LocateCopyFolder(diffFolder.Path), ".git");
        environment["GIT_WORK_TREE"] = Root;
        environment["GIT_INDEX_FILE"] = Path.Combine(diffFolder.Path, "model-index");
        environment["GIT_ATTR_SOURCE"] = StartTree;
        AddToIndex(ListModelFiles(), environment);
        return Git.Run(Root, environment, "diff", "--cached", "--text", "--no-ext-diff", "--no-textconv", StartTree);
    }

    private static string LocateCopyFolder(string workFolder) => Path.Combine(workFolder, "copy");

    private static string CommitStart(RepositoryFiles files, Ticket ticket, TemporaryFolder folder)
    {
        string root = LocateCopyFolder(folder.Path);
        CopyStartFiles(files, root);
        IReadOnlyDictionary<string, string> environment = Git.CreateBenchEnvironment(folder);
        Git.Run(root, environment, "init", "--quiet");
        ApplyStartDiff(ticket, folder, environment);
        Git.Run(root, environment, "add", "--all");
        Git.Run(root, environment, "commit", "--quiet", "--message", "Start of the ticket");
        return Git.Run(root, environment, "rev-parse", "HEAD^{tree}").Trim();
    }

    private static void ThrowIfOtherRulesApply(string workFolder)
    {
        for (DirectoryInfo? folder = new DirectoryInfo(workFolder); folder is not null; folder = folder.Parent)
        {
            IEnumerable<string> candidates =
                RulesTakenFromParentFolders.Select(name => Path.Combine(folder.FullName, name));
            string? found = candidates.FirstOrDefault(Path.Exists);
            if (found is not null)
            {
                throw new InvalidOperationException($"No copy below a repository or build rules: {found}");
            }
        }
    }

    private static void CopyStartFiles(RepositoryFiles files, string root)
    {
        Directory.CreateDirectory(root);
        foreach (string file in ListFiles(files.ProjectFolder))
        {
            CopyWithLf(
                source: Path.Combine(files.ProjectFolder, file),
                target: Path.Combine(root, file));
        }

        foreach (string rule in files.BuildRules)
        {
            CopyWithLf(source: rule, target: Path.Combine(root, Path.GetFileName(rule)));
        }
    }

    // Latin-1 keeps every byte, so only the line ends change.
    private static void CopyWithLf(string source, string target)
    {
        string content = Encoding.Latin1.GetString(File.ReadAllBytes(source));
        Directory.CreateDirectory(Path.Combine(target, ".."));
        File.WriteAllBytes(target, Encoding.Latin1.GetBytes(content.Replace("\r\n", "\n", StringComparison.Ordinal)));
    }

    private static void ApplyStartDiff(
        Ticket ticket,
        TemporaryFolder workFolder,
        IReadOnlyDictionary<string, string> environment)
    {
        if (File.Exists(ticket.StartDiff))
        {
            ApplyDiff(
                diffFile: ticket.StartDiff,
                root: LocateCopyFolder(workFolder.Path),
                scratchFolder: workFolder.Path,
                environment: environment);
        }
    }

    private static void ApplyDiff(
        string diffFile,
        string root,
        string scratchFolder,
        IReadOnlyDictionary<string, string> environment)
    {
        string diff = Path.Combine(scratchFolder, "applied.diff");
        CopyWithLf(source: diffFile, target: diff);
        Git.Run(root, environment, "apply", "--whitespace=nowarn", diff);
        File.Delete(diff);
    }

    private static IReadOnlyList<string> ListFiles(string root) =>
        [.. ListFiles(new DirectoryInfo(root), prefix: "").Order(StringComparer.Ordinal)];

    private static IEnumerable<string> ListFiles(DirectoryInfo folder, string prefix)
    {
        foreach (FileSystemInfo entry in folder.EnumerateFileSystemInfos())
        {
            string path = prefix + entry.Name;
            bool isLink = entry.Attributes.HasFlag(FileAttributes.ReparsePoint);
            bool isFolder = entry is DirectoryInfo;
            bool isLeftOut = LeftOut.Contains(entry.Name) && (isFolder || entry.Name == ".git");
            if (isLeftOut)
            {
                continue;
            }

            if (entry is DirectoryInfo subfolder && !isLink)
            {
                foreach (string file in ListFiles(subfolder, path + "/"))
                {
                    yield return file;
                }
            }
            else
            {
                yield return path;
            }
        }
    }

    private void AddToIndex(IReadOnlyList<string> files, IReadOnlyDictionary<string, string> environment)
    {
        foreach (string[] chunk in files.Chunk(FilesPerGitCall))
        {
            Git.Run(Root, environment, ["update-index", "--add", "--", .. chunk]);
        }

        string[] indexed = Git.Run(Root, environment, "ls-files", "-z").Split('\0');
        string[] refused = [.. files.Except(indexed, StringComparer.Ordinal)];
        if (refused.Length > 0)
        {
            throw new InvalidOperationException(
                $"The diff cannot show these files, git refuses their names: {string.Join(", ", refused)}");
        }
    }
}
