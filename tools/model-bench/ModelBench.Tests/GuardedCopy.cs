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
    {
        TestFile.Write(Path.Combine(_repository.Files.ProjectFolder, CheckFile), "dotnet test\n");
        Workspace workspace = Workspace.Create(_repository.Files, _repository.ReadTicket(), _workFolder);
        Scope = new ShellScope(
            Copy: workspace.Root,
            WorkFolder: workspace.WorkFolder,
            Skills: SkillSet.None,
            StartTree: workspace.StartTree,
            CanBuild: true,
            Wrapper: ShellWrapper.None);
    }

    public ShellScope Scope { get; }

    public string CheckScript => Path.Combine(Scope.Copy, CheckFile);

    public void Dispose()
    {
        _repository.Dispose();
        _workFolder.Dispose();
    }
}
