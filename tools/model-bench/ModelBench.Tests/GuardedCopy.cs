using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

internal sealed class GuardedCopy : IDisposable
{
    private const string CheckFile = ".githooks/check";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _workFolder = TemporaryFolder.Create("test-guarded");

    public GuardedCopy()
        : this(CopyKind.WithoutSkills)
    {
    }

    public GuardedCopy(CopyKind kind)
    {
        MockSkills.Write(_repository.Files);
        TestFile.Write(Path.Combine(_repository.Files.ProjectFolder, CheckFile), "dotnet test\n");
        Workspace = Workspace.Create(_repository.Files, _repository.ReadTicket(), _workFolder, kind);
        Scope = new ShellScope(
            Copy: Workspace.Root,
            WorkFolder: Workspace.WorkFolder,
            Skills: Workspace.HasSkills ? SkillSet.Full : SkillSet.None,
            StartTree: Workspace.StartTree,
            CanBuild: kind != CopyKind.WithSkillsToRead,
            Wrapper: ShellWrapper.None);
    }

    public Workspace Workspace { get; }

    public ShellScope Scope { get; }

    public string CheckScript => Path.Combine(Scope.Copy, CheckFile);

    public string FillInPaths(string command) => command
        .Replace("<copy>", WriteForShell(Scope.Copy), StringComparison.Ordinal)
        .Replace("<tmp>", WriteForShell(Workspace.TempFolder), StringComparison.Ordinal)
        .Replace("<origin>", WriteForShell(Workspace.OriginFolder), StringComparison.Ordinal);

    public void Dispose()
    {
        _repository.Dispose();
        _workFolder.Dispose();
    }

    // The guard refuses a command with unquoted backslashes, which the paths of Windows have.
    private static string WriteForShell(string path) => path.Replace('\\', '/');
}
