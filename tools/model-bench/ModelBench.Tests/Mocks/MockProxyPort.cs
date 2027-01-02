using System.Net;
using System.Net.Sockets;

namespace ModelBench.Tests.Mocks;

internal sealed class MockProxyPort : IDisposable
{
    private readonly TcpListener _listener;

    private MockProxyPort(TcpListener listener, string status)
    {
        _listener = listener;
        Answered = AnswerOnceAsync(status);
    }

    public Task Answered { get; }

    public static MockProxyPort AnswerOnce(int port, string status)
    {
        TcpListener listener = new TcpListener(IPAddress.Loopback, port);
        listener.Start();
        return new MockProxyPort(listener, status);
    }

    public void Dispose() => _listener.Dispose();

    private async Task AnswerOnceAsync(string status)
    {
        using TcpClient client = await _listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        await using StreamWriter writer = new StreamWriter(client.GetStream());
        await writer.WriteAsync($"HTTP/1.1 {status}\r\n\r\n");
    }
}
