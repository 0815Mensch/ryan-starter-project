using ModelBench.Copies;

namespace ModelBench.Bubblewrap;

public sealed record SharedFolders(
    string Copy,
    IReadOnlyList<string> Writable,
    IReadOnlyList<string> Protected,
    string TemporaryFolder,
    SymbolicLinks Links)
{
    public const string EmptiedTemporaryFolder = "/tmp";

    private const string GitFolder = ".git";

    private static readonly string[] InstructionFolders = [".claude", ".githooks", "tools"];

    public string? SessionGitFolder { get; init; }

    public static SharedFolders OfBuild(string copy) => new SharedFolders(
        Copy: copy,
        Writable: [copy],
        Protected: [Path.Combine(copy, GitFolder)],
        TemporaryFolder: EmptiedTemporaryFolder,
        Links: SymbolicLinks.Allowed);

    public static SharedFolders PrepareSession(Workspace workspace) =>
        workspace.HasSkills ? PrepareSkills(workspace) : OfBuild(workspace.Root);

    public string SourceOf(string path) =>
        SessionGitFolder is { } own && path == Path.Combine(Copy, GitFolder) ? own : path;

    public string FindSessionGitMarker() =>
        SessionGitFolder is null ? "" : Path.Combine(Copy, GitFolder, SessionGit.Marker);

    private static SharedFolders PrepareSkills(Workspace workspace)
    {
        string copy = workspace.Root;
        string gitFolder = Path.Combine(copy, GitFolder);
        string[] closed =
        [
            .. InstructionFolders.Select(folder => Path.Combine(copy, folder)),
            .. RepositorySettings.CloseHooks(gitFolder),
            .. RepositorySettings.CloseHooks(workspace.OriginFolder),
            RepositorySettings.LocateFile(workspace.OriginFolder),
        ];
        return new SharedFolders(
            Copy: copy,
            Writable: [copy, gitFolder, workspace.OriginFolder, workspace.TempFolder],
            Protected: closed,
            TemporaryFolder: workspace.TempFolder,
            Links: SymbolicLinks.Refused)
        {
            SessionGitFolder = SessionGit.Create(workspace),
        };
    }
}

public enum SymbolicLinks
{
    Allowed,
    Refused,
}
