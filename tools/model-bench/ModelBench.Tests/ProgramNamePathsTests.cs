using ModelBench.Copies;
using ModelBench.Guard;

namespace ModelBench.Tests;

public sealed class ProgramNamePathsTests : IDisposable
{
    private readonly TemporaryFolder _workFolder = TemporaryFolder.Create("test-program-names");

    public void Dispose() => _workFolder.Dispose();

    [Theory]
    [InlineData("ls grep /etc/x")]
    [InlineData("cat grep /etc/x")]
    [InlineData("head grep /etc/x")]
    [InlineData("tail grep /etc/x")]
    [InlineData("wc grep /etc/x")]
    [InlineData("sha256sum grep /etc/x")]
    [InlineData("mkdir grep /etc/x")]
    [InlineData("cp grep /etc/x ../tmp")]
    [InlineData("mv grep /etc/x ../tmp")]
    [InlineData("rm grep /etc/x")]
    [InlineData("head cat grep /etc/x")]
    [InlineData("cat echo /etc/x")]
    [InlineData("sed p grep /etc/x")]
    [InlineData("rg root grep /etc/x")]
    [InlineData("git diff grep /etc/x")]
    [InlineData("git -C src diff grep /etc/x")]
    [InlineData("dotnet build grep /etc/x")]
    [InlineData("find grep /etc/x")]
    [InlineData("find . -exec cat grep /etc/x {} +")]
    [InlineData("xargs cat grep /etc/x")]
    [InlineData("dotnet run tools/wait-job/WaitJob.cs -- cat grep /etc/x")]
    public void Assert_an_outside_file_after_a_file_named_like_a_program_is_found(string command) =>
        Assert.Equal(["Bash: /etc/x"], FindInCommand(command));

    [Theory]
    [InlineData("xargs grep /class/ src")]
    [InlineData("git grep /class/ src")]
    [InlineData("git -C src grep /class/")]
    [InlineData("git -c color.ui=never grep /class/")]
    [InlineData("git --git-dir .git grep /class/")]
    [InlineData("git log -c --grep /class/")]
    [InlineData("git log -C -S /class/")]
    [InlineData("find . -exec grep /class/ {} +")]
    [InlineData("find . -execdir grep /class/ {} +")]
    [InlineData(@"find . -ok grep /class/ {} \;")]
    [InlineData(@"find . -okdir grep /class/ {} \;")]
    [InlineData("find . -exec sudo grep /class/ {} +")]
    [InlineData("dotnet run tools/wait-job/WaitJob.cs -- --timeout 5 grep /class/ src")]
    public void Assert_the_pattern_of_a_program_started_by_another_one_passes(string command) =>
        Assert.Empty(FindInCommand(command));

    private IReadOnlyList<string> FindInCommand(string command) =>
        GivenCommand.FindOutsidePaths(
            command,
            new PathScope(WorkFolder: _workFolder.Path, SessionOutputFolder: "", IsShellClosedIn: false));
}
