using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class LaunchedScriptTests : IDisposable
{
    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-launched");

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData("shelf")]
    [InlineData("shelf.exe")]
    public async Task Assert_a_launched_script_gets_arguments_and_input_and_gives_its_exit_code(string name)
    {
        string program = LaunchedScript.Write(
            Path.Combine(_folder.Path, "Jo Doe", name),
            "#!/bin/bash\nprintf '%s|' \"$@\"\ncat\nexit 3\n");

        ProcessOutcome outcome = await ProcessRunner.RunAsync(new ProcessRequest(
            FileName: program,
            Arguments: ["late fee", "*", "say \"oak\"", @"C:\Jo Doe\", "", "two\nlines"],
            Environment: UserEnvironment.Read(),
            Folder: _folder.Path,
            Input: "due",
            TimeLimit: TimeSpan.FromMinutes(1)));

        const string expected = "late fee|*|say \"oak\"|C:\\Jo Doe\\||two\nlines|due";
        Assert.Equal(new Finished(ExitCode: 3, Output: expected, Errors: ""), outcome);
    }
}
