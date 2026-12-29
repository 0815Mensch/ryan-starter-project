using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class MockBuildHostTests
{
    [Fact]
    public void Assert_each_quick_build_gets_its_own_compile_server()
    {
        Dictionary<string, string> first = MockBuildHost.PrepareQuickEnvironment(new Dictionary<string, string>());
        Dictionary<string, string> second = MockBuildHost.PrepareQuickEnvironment(new Dictionary<string, string>());

        Assert.NotEqual(first["SharedCompilationId"], second["SharedCompilationId"]);
    }
}
