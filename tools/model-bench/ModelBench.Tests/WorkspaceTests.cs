using ModelBench.Copies;

namespace ModelBench.Tests;

[Collection(ProcessEnvironment.Name)]
public sealed class WorkspaceTests : IDisposable
{
    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-work");

    public void Dispose()
    {
        _work.Dispose();
    }

    [Theory]
    [InlineData("GIT_CONFIG_NOSYSTEM")]
    [InlineData("GIT_ATTR_NOSYSTEM")]
    public void Assert_git_files_of_the_system_are_switched_off(string variable)
    {
        IReadOnlyDictionary<string, string> environment = Git.CreateBenchEnvironment(_work);

        Assert.Equal("1", environment[variable]);
    }
}
