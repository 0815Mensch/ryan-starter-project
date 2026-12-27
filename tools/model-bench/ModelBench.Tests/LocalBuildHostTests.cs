using System.Runtime.Versioning;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Tests;

[Collection(ProcessEnvironment.Name)]
public sealed class LocalBuildHostTests : IDisposable
{
    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-host");

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("ANTHROPIC_API_KEY")]
    [InlineData("GIT_DIR")]
    [InlineData("NoWarn")]
    public async Task Assert_variables_a_build_does_not_need_are_kept_from_it(string variable)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "env is not on the PATH of Windows.");

        string output = await RunWithAsync(variable, "from the user", "env");

        Assert.Contains("PATH=", output, StringComparison.Ordinal);
        Assert.Contains("SHELF=oak", output, StringComparison.Ordinal);
        Assert.DoesNotContain(variable, output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("bin/sh.exe")]
    [InlineData("usr/bin/sh.exe")]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_a_shell_that_is_only_beside_git_is_found(string shell)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "A script cannot stand in for a program on Windows.");
        string shellFile = Path.Combine(_folder.Path, shell);
        TestFile.Write(shellFile, "#!/bin/sh\necho found beside git\n");
        File.SetUnixFileMode(shellFile, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        TestFile.Write(Path.Combine(_folder.Path, "cmd", "git.exe"), "");

        string output = await RunWithAsync("PATH", Path.Combine(_folder.Path, "cmd"), "sh");

        Assert.Equal("found beside git\n", output);
    }

    private async Task<string> RunWithAsync(string variable, string value, string program)
    {
        ProcessRequest request = new ProcessRequest(
            FileName: program,
            Arguments: [],
            Environment: new Dictionary<string, string> { ["SHELF"] = "oak" },
            Folder: _folder.Path,
            Input: "",
            TimeLimit: TimeSpan.FromMinutes(1));
        List<Task<BuildRun>> started = [];
        ProcessEnvironment.RunWith(
            variable,
            value,
            action: () => started.Add(new LocalBuildHost().RunAsync(_folder.Path, request)));
        Ran run = Assert.IsType<Ran>(await Assert.Single(started));
        return Assert.IsType<Finished>(run.Outcome).Output;
    }
}
