using System.Net;
using System.Net.Sockets;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ReservedPortTests
{
    private const int RequestsForAFreePort = 100_000;

    [Fact]
    public void Assert_no_other_program_is_given_a_reserved_port()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows does not hold a port that tests can listen on.");
        using ReservedPort reserved = ReservedPort.Reserve();

        IEnumerable<int> givenPorts = Enumerable.Range(0, RequestsForAFreePort).Select(_ => AskForFreePort());

        Assert.DoesNotContain(reserved.Number, givenPorts);
    }

    [Fact]
    public async Task Assert_a_test_can_listen_on_a_reserved_port()
    {
        using ReservedPort reserved = ReservedPort.Reserve();
        using TcpListener listener = new TcpListener(IPAddress.Loopback, reserved.Number);
        using TcpClient client = new TcpClient();

        listener.Start();
        await client.ConnectAsync(IPAddress.Loopback, reserved.Number, TestContext.Current.CancellationToken);

        Assert.True(client.Connected);
    }

    private static int AskForFreePort()
    {
        using ReservedPort given = ReservedPort.Reserve();
        return given.Number;
    }
}
