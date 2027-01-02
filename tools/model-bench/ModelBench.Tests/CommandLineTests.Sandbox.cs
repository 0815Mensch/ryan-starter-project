using ModelBench.Sandbox;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class CommandLineTests
{
    [Fact]
    public async Task Assert_a_sandbox_that_is_still_there_ends_the_call_with_its_reason()
    {
        MockSessions sessions = new MockSessions(_ => throw new SandboxLeftException("still there"));

        ExitCode exitCode = await RunAsync(
            sessions,
            "haiku+skills",
            "--ticket",
            MockRepository.TicketName,
            "--builds",
            "local");

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Contains("Stopped: still there", _output.ToString(), StringComparison.Ordinal);
    }
}
