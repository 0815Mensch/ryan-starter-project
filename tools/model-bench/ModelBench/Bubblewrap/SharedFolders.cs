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

    public static SharedFolders OfBuild(string copy) => new SharedFolders(
        Copy: copy,
        Writable: [copy],
        Protected: [Path.Combine(copy, GitFolder)],
        TemporaryFolder: EmptiedTemporaryFolder,
        Links: SymbolicLinks.Allowed);

    public static SharedFolders PrepareSession(Workspace workspace) =>
        workspace.HasSkills ? PrepareSkills(workspace) : OfBuild(workspace.Root);

    private static SharedFolders PrepareSkills(Workspace workspace)
    {
        string copy = workspace.Root;
        string gitFolder = Path.Combine(copy, GitFolder);
        return new SharedFolders(
            Copy: copy,
            Writable: [copy, gitFolder, workspace.OriginFolder, workspace.TempFolder],
            Protected:
            [
                .. InstructionFolders.Select(folder => Path.Combine(copy, folder)),
                .. RepositorySettings.Close(gitFolder),
                .. RepositorySettings.Close(workspace.OriginFolder),
            ],
            TemporaryFolder: workspace.TempFolder,
            Links: SymbolicLinks.Refused);
    }
}

public enum SymbolicLinks
{
    Allowed,
    Refused,
}
