using ModelBench.Copies;
using ModelBench.Guard;

namespace ModelBench.Tests;

public sealed class SkilledDotnetPathTests : IDisposable
{
    private readonly GuardedCopy _guarded = new GuardedCopy(CopyKind.WithSkills);

    private readonly TemporaryFolder _elsewhere = TemporaryFolder.Create("test-elsewhere");

    public void Dispose()
    {
        _guarded.Dispose();
        _elsewhere.Dispose();
    }

    [Theory]
    [InlineData("dotnet test \"<tmp>\"/clone")]
    [InlineData("dotnet test --project \"<tmp>\"/clone/tests")]
    [InlineData("dotnet build --solution=\"<tmp>\"/clone/Toolshed.slnx")]
    [InlineData("dotnet restore \"<copy>\"/src")]
    [InlineData("cd ../tmp/clone && dotnet test \"<copy>\"")]
    [InlineData("cd .. && dotnet test tmp/clone")]
    [InlineData("dotnet run tools/wait-job/WaitJob.cs -- dotnet test --project \"<tmp>\"/clone")]
    public void Assert_a_path_in_an_allowed_folder_passes(string command) =>
        Assert.IsType<Allowed>(Judge(command));

    [Theory]
    [InlineData("dotnet test /elsewhere")]
    [InlineData("dotnet test --project \"<tmp>\"-other")]
    [InlineData("dotnet test \"<origin>\"")]
    [InlineData("dotnet test \"<tmp>\"/../../elsewhere")]
    [InlineData("dotnet test \"<tmp>\"/clone/../../copy")]
    [InlineData("dotnet test ../tmp/clone")]
    [InlineData("dotnet build -o \"<tmp>\"/clone")]
    public void Assert_a_path_outside_the_allowed_folders_is_refused(string command) =>
        Assert.IsType<Refused>(Judge(command));

    [Theory]
    [InlineData("dotnet test \"<tmp>\"/shortcut")]
    [InlineData("cd ../tmp && dotnet test \"<tmp>\"/shortcut")]
    [InlineData("cd ../tmp && dotnet test shortcut")]
    public void Assert_a_link_does_not_lead_dotnet_out_of_the_allowed_folders(string command)
    {
        LinkOrSkip.CreateFolderLink(Path.Combine(_guarded.Workspace.TempFolder, "shortcut"), _elsewhere.Path);

        Assert.IsType<Refused>(Judge(command));
    }

    private ShellDecision Judge(string command) =>
        ShellRules.Judge(_guarded.FillInPaths(command), _guarded.Scope);
}
