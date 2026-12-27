using System.Text;

namespace ModelBench.Copies;

public sealed class Workspace
{
    private const int FilesPerGitCall = 50; // Windows limits the length of a command line.

    private static readonly string[] LeftOut = ["bin", "obj", ".git"];

    // What git or the .NET build would take over from a folder above the copy.
    private static readonly string[] OutsideRules =
    [
        ".git",
        "Directory.Build.props",
        "Directory.Build.targets",
        "Directory.Packages.props",
        ".editorconfig",
        "global.json",
        "nuget.config",
        "NuGet.config",
        "NuGet.Config",
    ];

    private Workspace(string workFolder, string startTree)
    {
        WorkFolder = workFolder;
        StartTree = startTree;
    }

    public string WorkFolder { get; }

    public string Root => CopyFolder(WorkFolder);

    public string TempFolder => Path.Combine(WorkFolder, "tmp");

    public string StartTree { get; }

    public static Workspace Create(RepositoryFiles files, Ticket ticket, TemporaryFolder workFolder)
    {
        ThrowIfOtherRulesApply(workFolder.Path);
        string root = CopyFolder(workFolder.Path);
        CopyStartFiles(files, root);
        IReadOnlyDictionary<string, string> environment = Git.BenchEnvironment(workFolder);
        Git.Run(root, environment, "init", "--quiet");
        ApplyStartDiff(ticket, workFolder, environment);
        Git.Run(root, environment, "add", "--all");
        Git.Run(root, environment, "commit", "--quiet", "--message", "Start of the ticket");
        string startTree = Git.Run(root, environment, "rev-parse", "HEAD^{tree}").Trim();
        Workspace workspace = new Workspace(workFolder.Path, startTree);
        Directory.CreateDirectory(workspace.TempFolder);
        return workspace;
    }

    public IReadOnlyList<string> ModelFiles() => ListFiles(Root);

    // A repository of the runner's own: the settings, ignore and attribute files in the copy's
    // .git folder have no say, and attributes come from the start tree instead of the model's files.
    public string DiffFromStart()
    {
        using TemporaryFolder diffFolder = TemporaryFolder.Create("diff");
        Dictionary<string, string> environment = new Dictionary<string, string>(
            Git.BenchEnvironment(diffFolder),
            StringComparer.Ordinal);
        Git.Run(diffFolder.Path, environment, "init", "--quiet", "--bare", "repository");
        environment["GIT_DIR"] = Path.Combine(diffFolder.Path, "repository");
        environment["GIT_WORK_TREE"] = Root;
        environment["GIT_ALTERNATE_OBJECT_DIRECTORIES"] = Path.Combine(Root, ".git", "objects");
        environment["GIT_ATTR_SOURCE"] = StartTree;
        AddToIndex(ModelFiles(), environment);
        return Git.Run(Root, environment, "diff", "--cached", "--text", "--no-ext-diff", "--no-textconv", StartTree);
    }

    private static string CopyFolder(string workFolder) => Path.Combine(workFolder, "copy");

    private static void ThrowIfOtherRulesApply(string workFolder)
    {
        for (DirectoryInfo? folder = new DirectoryInfo(workFolder); folder is not null; folder = folder.Parent)
        {
            IEnumerable<string> candidates = OutsideRules.Select(name => Path.Combine(folder.FullName, name));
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
            CopyWithLf(Path.Combine(files.ProjectFolder, file), Path.Combine(root, file));
        }

        foreach (string rule in files.BuildRules)
        {
            CopyWithLf(rule, Path.Combine(root, Path.GetFileName(rule)));
        }
    }

    // Latin-1 keeps every byte, so only the line ends change.
    private static void CopyWithLf(string source, string target)
    {
        string content = Encoding.Latin1.GetString(File.ReadAllBytes(source));
        Directory.CreateDirectory(Path.Combine(target, ".."));
        File.WriteAllBytes(target, Encoding.Latin1.GetBytes(content.Replace("\r\n", "\n", StringComparison.Ordinal)));
    }

    // The diff is applied from a file beside the copy and removed again: the model never sees it.
    private static void ApplyStartDiff(
        Ticket ticket,
        TemporaryFolder workFolder,
        IReadOnlyDictionary<string, string> environment)
    {
        if (!File.Exists(ticket.StartDiff))
        {
            return;
        }

        string diff = Path.Combine(workFolder.Path, "start.diff");
        CopyWithLf(ticket.StartDiff, diff);
        Git.Run(CopyFolder(workFolder.Path), environment, "apply", "--whitespace=nowarn", diff);
        File.Delete(diff);
    }

    // Relative paths with '/'. A link is listed as itself and never entered.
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

    // git leaves out names such as "git~1" with only a message: the diff would hide those files.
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
