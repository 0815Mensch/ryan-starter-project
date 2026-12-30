using System.Net;
using System.Net.Sockets;
using ModelBench.Sandbox;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ProxyPortTests
{
    [Fact]
    public async Task Assert_a_later_session_starts_although_the_port_of_the_first_is_taken()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync("gpt-oss:20b/haiku");
        using Socket other = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        run.ClaudeOutput = MockReviewedRun.FinishReview("claude-session", MockReviewedRun.FindsFault).Output;
        run.OnClaude = _ =>
        {
            run.OnClaude = _ => { };
            ListenUnlessTaken(other, Assert.IsType<ProxyOnly>(run.Sandbox.Specs[0].Network).Port);
        };

        await run.RunToResultAsync();

        Assert.True(run.Sandbox.Commands.Count > 1, "The writer had no second session.");
    }

    private static void ListenUnlessTaken(Socket socket, int port)
    {
        try
        {
            socket.Bind(new IPEndPoint(IPAddress.Loopback, port));
            socket.Listen();
        }
        catch (SocketException exception) when (exception.SocketErrorCode == SocketError.AddressAlreadyInUse)
        {
            // Another program was faster: the port is taken, as the test needs it.
        }
    }
}
