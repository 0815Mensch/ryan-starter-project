using ModelBench.Grading;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class MockBuildHostTests
{
    [Fact]
    public async Task Assert_each_quick_build_gets_its_own_compile_server()
    {
        string first = await ReadCompileServerNameAsync();
        string second = await ReadCompileServerNameAsync();

        Assert.NotEmpty(first);
        Assert.NotEqual(first, second);
    }

    private static async Task<string> ReadCompileServerNameAsync()
    {
        ProcessRequest command = new ProcessRequest(
            FileName: "sh",
            Arguments: ["-c", "printf %s \"$SharedCompilationId\""],
            Environment: new Dictionary<string, string>(),
            Folder: Path.GetTempPath(),
            Input: "",
            TimeLimit: TimeSpan.FromMinutes(1));

        Ran run = Assert.IsType<Ran>(await MockBuildHost.BuildQuicklyAsync(command));

        return run.Outcome.Output;
    }
}
