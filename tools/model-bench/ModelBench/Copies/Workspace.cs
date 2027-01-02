using System.IO.Enumeration;
using ModelBench.Running;
using ModelBench.Sandbox;

namespace ModelBench.Copies;

public sealed class Workspace
{
    private const string GitFolder = ".git";

    private static ReadOnlySpan<byte> WindowsLineEnd => "\r\n"u8;

    public static readonly EnumerationOptions EveryEntry = new EnumerationOptions
    {
        AttributesToSkip = FileAttributes.None,
        IgnoreInaccessible = false,
        RecurseSubdirectories = true,
    };

    private static readonly EnumerationOptions ExactCase = new EnumerationOptions
    {
        AttributesToSkip = FileAttributes.None,
        MatchCasing = MatchCasing.CaseSensitive,
    };

    private readonly StartContent _start;

    private Workspace(
        StartContent start,
        string workFolder,
        string startTree,
        IReadOnlyDictionary<string, string> gitEnvironment)
    {
        _start = start;
        WorkFolder = workFolder;
        StartTree = startTree;
        GitEnvironment = gitEnvironment;
    }

    public string WorkFolder { get; }

    public string Root => LocateCopyFolder(WorkFolder);

    public string TempFolder => LocateTempFolder(WorkFolder);

    public string OriginFolder => SkillCopy.LocateOrigin(WorkFolder);

    public CopyKind Kind => _start.Kind;

    public bool HasSkills => Kind != CopyKind.WithoutSkills;

    public string StartTree { get; }

    public IReadOnlyDictionary<string, string> GitEnvironment { get; }

    public static Workspace Create(
        RepositoryFiles files,
        Ticket ticket,
        TemporaryFolder workFolder,
        CopyKind kind = CopyKind.WithoutSkills,
        StartSpec spec = StartSpec.None) =>
        Create(new StartContent(files, ticket, kind, spec), workFolder);

    public static Workspace CreateToCompare(
        RepositoryFiles files,
        Ticket ticket,
        TemporaryFolder workFolder,
        CopyKind comparedWith)
    {
        StartSpec spec = File.Exists(ticket.SpecFile) ? StartSpec.Approved : StartSpec.None;
        return Create(new StartContent(files, ticket, ToCompareWith(comparedWith), spec), workFolder);
    }

    public static string LocateCopyFolder(string workFolder) => Path.Combine(workFolder, "copy");

    public static string LocateTempFolder(string workFolder) => Path.Combine(workFolder, "tmp");

    public Workspace CreateStartToCompareIn(TemporaryFolder workFolder) =>
        Create(_start with { Kind = ToCompareWith(Kind) }, workFolder);

    public Workspace Duplicate(TemporaryFolder workFolder)
    {
        CopyKind kind = Kind == CopyKind.WithSkillsToCompare ? CopyKind.WithSkillsToRead : Kind;
        Workspace duplicate = Create(_start with { Kind = kind }, workFolder);
        if (HasOrigin)
        {
            duplicate.ReplaceFilesAndHistoryWith(this, isKept: InstructionFiles.Contain);
        }
        else
        {
            duplicate.ReplaceWorkWith(this);
        }

        return duplicate;
    }

    public Workspace CreateStartIn(TemporaryFolder workFolder) => Create(_start, workFolder);

    public void ReplaceWorkWith(Workspace other) => ReplaceFilesWith(other, isKept: InstructionFiles.Contain);

    public void ReplaceFilesAndHistoryWith(Workspace other, Func<string, bool> isKept)
    {
        ReplaceFilesWith(other, isKept);
        GitHistory.Replace(Path.Combine(Root, GitFolder), with: Path.Combine(other.Root, GitFolder));
        GitHistory.Replace(OriginFolder, with: other.OriginFolder);
    }

    public IReadOnlyList<string> ListModelFiles() => ListFiles(Root);

    public void ReplaceFilesWith(Workspace other, Func<string, bool> isKept)
    {
        foreach (string file in ListModelFiles().Where(file => !isKept(file)))
        {
            DeleteWithEmptyFolders(new FileInfo(Path.Combine(Root, file)));
        }

        foreach (string file in other.ListModelFiles().Where(file => !isKept(file)))
        {
            CopyUnlessLink(source: Path.Combine(other.Root, file), target: Path.Combine(Root, file));
        }
    }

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
        IReadOnlyDictionary<string, string> bench = Git.CreateBenchEnvironment(diffFolder);
        if (CommitStart(_start, diffFolder, bench) != StartTree)
        {
            throw new InvalidOperationException($"The start of {_start.Ticket.Name} changed since the copy was made.");
        }

        Dictionary<string, string> environment = new Dictionary<string, string>(bench, StringComparer.Ordinal);
        environment["GIT_DIR"] = Path.Combine(LocateCopyFolder(diffFolder.Path), GitFolder);
        environment["GIT_WORK_TREE"] = Root;
        environment["GIT_INDEX_FILE"] = Path.Combine(diffFolder.Path, "model-index");
        environment["GIT_ATTR_SOURCE"] = StartTree;
        AddToIndex(ListModelFiles(), environment);
        return Git.Run(Root, environment, "diff", "--cached", "--text", "--no-ext-diff", "--no-textconv", StartTree);
    }

    private static CopyKind ToCompareWith(CopyKind kind) =>
        kind == CopyKind.WithoutSkills ? CopyKind.WithoutSkills : CopyKind.WithSkillsToCompare;

    private bool HasOrigin => Kind is CopyKind.WithSkills or CopyKind.WithSkillsToRead;

    private static Workspace Create(StartContent start, TemporaryFolder workFolder)
    {
        ParentFolderRules.ThrowIfAnyApply(workFolder.Path, start.Kind);
        IReadOnlyDictionary<string, string> bench = Git.CreateBenchEnvironment(workFolder);
        Git.ThrowIfTooOld(Git.Run(workFolder.Path, bench, "--version"));
        string startTree = CommitStart(start, workFolder, bench);
        Workspace workspace = new Workspace(
            start,
            workFolder: workFolder.Path,
            startTree: startTree,
            gitEnvironment: bench);
        Directory.CreateDirectory(workspace.TempFolder);
        if (workspace.HasOrigin)
        {
            SkillCopy.CreateOrigin(workspace);
        }

        if (start.Kind == CopyKind.WithSkills)
        {
            SkillCopy.InstallGitHook(workspace);
        }

        return workspace;
    }

    private static void DeleteWithEmptyFolders(FileInfo file)
    {
        file.Delete();
        DirectoryInfo? folder = file.Directory;
        while (folder is not null && !folder.EnumerateFileSystemInfos().Any())
        {
            folder.Delete();
            folder = folder.Parent;
        }
    }

    private static void CopyUnlessLink(string source, string target)
    {
        if (FileSystemEntries.IsLink(File.GetAttributes(source)))
        {
            return;
        }

        Directory.CreateDirectory(Path.Combine(target, ".."));
        File.Copy(source, target);
    }

    private static string CommitStart(
        StartContent start,
        TemporaryFolder folder,
        IReadOnlyDictionary<string, string> environment)
    {
        string root = LocateCopyFolder(folder.Path);
        CopyStartFiles(start, root);
        Git.Run(root, environment, "init", "--quiet");
        ApplyStartDiff(start.Ticket, folder, environment);
        Git.Run(root, environment, "add", "--all");
        Git.Run(root, Git.WithFixedDate(environment), "commit", "--quiet", "--message", "Start of the ticket");
        return Git.Run(root, environment, "rev-parse", "HEAD^{tree}").Trim();
    }

    private static void CopyStartFiles(StartContent start, string root)
    {
        RepositoryFiles files = start.Files;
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

        foreach ((string source, string name) in StartTicketFiles.Of(start.Spec, start.Ticket))
        {
            CopyWithLf(source: source, target: Path.Combine(root, name));
        }

        foreach (string file in ListSkillFiles(start))
        {
            string source = Path.Combine(files.Root, file);
            string target = Path.Combine(root, file);
            if (file == WorkerInstructions.FileName) { WorkerInstructions.CopyTo(source, target); }
            else { CopyWithLf(source: source, target: target); }
        }
    }

    private static IEnumerable<string> ListSkillFiles(StartContent start)
    {
        IEnumerable<string> paths = start.Kind == CopyKind.WithoutSkills ? [] : SkillCopy.Paths;
        return paths.SelectMany(path =>
        {
            string source = Path.Combine(start.Files.Root, path);
            return Directory.Exists(source) ? ListFiles(source).Select(file => $"{path}/{file}") : [path];
        });
    }

    private static void CopyWithLf(string source, string target)
    {
        ReadOnlySpan<byte> rest = File.ReadAllBytes(source);
        Directory.CreateDirectory(Path.Combine(target, ".."));
        using FileStream copy = File.Create(target);
        for (int end = rest.IndexOf(WindowsLineEnd); end >= 0; end = rest.IndexOf(WindowsLineEnd))
        {
            copy.Write(rest[..end]);
            rest = rest[(end + 1)..];
        }

        copy.Write(rest);
    }

    private static void ApplyStartDiff(
        Ticket ticket,
        TemporaryFolder workFolder,
        IReadOnlyDictionary<string, string> environment)
    {
        foreach (string startDiff in ticket.ExistingStartDiffs)
        {
            ApplyDiff(
                diffFile: startDiff,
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

    private static IReadOnlyList<string> ListFiles(string root)
    {
        if (FileSystemEntries.IsLink(File.GetAttributes(root)))
        {
            throw new InvalidOperationException($"Not listed, a link stands in place of the folder {root}");
        }

        FileSystemEnumerable<string> files = new FileSystemEnumerable<string>(
            root,
            (ref FileSystemEntry entry) => Path.Join(
                    entry.Directory[entry.RootDirectory.Length..].TrimStart(Path.DirectorySeparatorChar),
                    entry.FileName)
                .Replace(Path.DirectorySeparatorChar, '/'),
            EveryEntry)
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) => !IsLeftOut(ref entry) && !IsEntered(ref entry),
            ShouldRecursePredicate = (ref FileSystemEntry entry) => !IsLeftOut(ref entry) && IsEntered(ref entry),
        };
        return [.. files.Order(StringComparer.Ordinal)];
    }

    private static bool IsLeftOut(ref FileSystemEntry entry) =>
        IsOpenedAs(ref entry, GitFolder)
        || (entry.IsDirectory && (IsOpenedAs(ref entry, "bin") || IsOpenedAs(ref entry, "obj")));

    private static bool IsOpenedAs(ref FileSystemEntry entry, string name)
    {
        if (!entry.FileName.Equals(name, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (entry.FileName.SequenceEqual(name))
        {
            return true;
        }

        // Where names ignore case, a build opens `Obj` as `obj`, though no folder is listed as `obj`.
        string folder = entry.Directory.ToString();
        return Path.Exists(Path.Combine(folder, name))
            && !Directory.EnumerateFileSystemEntries(folder, name, ExactCase).Any();
    }

    private static bool IsEntered(ref FileSystemEntry entry) =>
        entry.IsDirectory && !FileSystemEntries.IsLink(entry.Attributes);

    private void AddToIndex(IReadOnlyList<string> files, IReadOnlyDictionary<string, string> environment)
    {
        string list = string.Join('\0', files);
        Git.RunWithInput(Root, environment, input: list, "update-index", "--add", "-z", "--stdin");
        string[] indexed = Git.Run(Root, environment, "ls-files", "-z").Split('\0');
        string[] refused = [.. files.Except(indexed, StringComparer.Ordinal)];
        if (refused.Length > 0)
        {
            throw new InvalidOperationException(
                $"The diff cannot show these files, git refuses their names: {string.Join(", ", refused)}");
        }
    }

    private sealed record StartContent(RepositoryFiles Files, Ticket Ticket, CopyKind Kind, StartSpec Spec);
}
