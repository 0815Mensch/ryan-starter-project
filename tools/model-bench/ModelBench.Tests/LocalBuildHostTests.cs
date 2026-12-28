using System.Runtime.Versioning;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class LocalBuildHostTests : IDisposable
{
    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-host");

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("ANTHROPIC_API_KEY")]
    [InlineData("GH_TOKEN")]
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

    [Fact]
    public async Task Assert_a_build_gets_the_variables_a_session_gets()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "env is not on the PATH of Windows.");

        string output = await RunWithAsync("DOTNET_CLI_HOME", "/shelf", "env");

        Assert.Contains("DOTNET_CLI_HOME=/shelf", output, StringComparison.Ordinal);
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
        Dictionary<string, string> environment = UserEnvironment.Read();
        environment[variable] = value;
        Ran run = Assert.IsType<Ran>(await new LocalBuildHost(environment).RunAsync(_folder.Path, request));
        return Assert.IsType<Finished>(run.Outcome).Output;
    }
}
