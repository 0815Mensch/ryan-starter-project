using System.Net;
using System.Net.Sockets;

namespace ModelBench.Tests.Mocks;

internal sealed class MockProxyPort : IDisposable
{
    private readonly TcpListener _listener;

    private MockProxyPort(TcpListener listener, Task answered)
    {
        _listener = listener;
        Answered = answered;
    }

    public Task Answered { get; }

    public static MockProxyPort AnswerOnce(int port, string status)
    {
        TcpListener listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        return new MockProxyPort(listener, AnswerOnceAsync(listener, status));
    }

    public void Dispose() => _listener.Dispose();

    private static async Task AnswerOnceAsync(TcpListener listener, string status)
    {
        using TcpClient client = await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        await using StreamWriter writer = new StreamWriter(client.GetStream());
        await writer.WriteAsync($"HTTP/1.1 {status}\r\n\r\n");
    }
}
