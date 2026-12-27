using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Starter.Tests;

internal sealed class MockServer : IDisposable
{
    private const string HeadEnd = "\r\n\r\n";

    private static readonly MockAnswer NotFound = new MockAnswer(HttpStatusCode.NotFound, Body: "{}", Location: null);

    private readonly TcpListener _listener = new TcpListener(IPAddress.Loopback, port: 0);

    private readonly CancellationTokenSource _stop = new CancellationTokenSource();

    private readonly ConcurrentDictionary<string, MockAnswer> _answers = new ConcurrentDictionary<string, MockAnswer>();

    private readonly ConcurrentDictionary<string, bool> _silentRequests = new ConcurrentDictionary<string, bool>();

    private readonly ConcurrentQueue<ReceivedRequest> _requests = new ConcurrentQueue<ReceivedRequest>();

    public string Address => $"http://{_listener.LocalEndpoint}";

    public IReadOnlyList<ReceivedRequest> Requests => [.. _requests];

    public void Start()
    {
        _listener.Start();
        _ = AcceptConnectionsAsync();
    }

    public void Answer(string request, HttpStatusCode status, string body, string? location = null) =>
        _answers[request] = new MockAnswer(status, Body: body, Location: location);

    public void KeepSilentOn(string request) => _silentRequests[request] = true;

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Dispose();
        _stop.Dispose();
    }

    private async Task AcceptConnectionsAsync()
    {
        CancellationToken stop = _stop.Token;
        while (!stop.IsCancellationRequested)
        {
            TcpClient client = await _listener.AcceptTcpClientAsync(stop);
            _ = AnswerAsync(client, stop);
        }
    }

    private async Task AnswerAsync(TcpClient client, CancellationToken stop)
    {
        using TcpClient connection = client;
        NetworkStream stream = connection.GetStream();
        ReceivedRequest request = await ReadRequestAsync(stream, stop);
        _requests.Enqueue(request);
        if (_silentRequests.ContainsKey(request.Line))
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, stop);
        }

        MockAnswer answer = _answers.GetValueOrDefault(request.Line, NotFound);
        await stream.WriteAsync(BuildAnswer(answer), stop);
    }

    private static async Task<ReceivedRequest> ReadRequestAsync(NetworkStream stream, CancellationToken stop)
    {
        List<byte> received = [];
        byte[] buffer = new byte[4096];
        int bodyStart = -1;
        while (bodyStart < 0)
        {
            received.AddRange(buffer.AsSpan(0, await ReadSomeAsync(stream, buffer, stop)));
            int headLength = Encoding.Latin1.GetString([.. received]).IndexOf(HeadEnd, StringComparison.Ordinal);
            bodyStart = headLength < 0 ? -1 : headLength + HeadEnd.Length;
        }

        string[] head = Encoding.Latin1.GetString([.. received[..bodyStart]]).Split("\r\n");
        int bodyLength = int.Parse(FindHeader(head, "Content-Length") ?? "0");
        while (received.Count < bodyStart + bodyLength)
        {
            received.AddRange(buffer.AsSpan(0, await ReadSomeAsync(stream, buffer, stop)));
        }

        string line = head[0][..head[0].LastIndexOf(' ')];
        string body = Encoding.UTF8.GetString([.. received[bodyStart..]]);
        return new ReceivedRequest(Line: line, Authorization: FindHeader(head, "Authorization"), Body: body);
    }

    private static async Task<int> ReadSomeAsync(NetworkStream stream, byte[] buffer, CancellationToken stop)
    {
        int count = await stream.ReadAsync(buffer, stop);
        return count > 0 ? count : throw new EndOfStreamException("The request ended too early.");
    }

    private static string? FindHeader(string[] head, string name)
    {
        string start = $"{name}: ";
        return Array.Find(head, line => line.StartsWith(start, StringComparison.OrdinalIgnoreCase))?[start.Length..];
    }

    private static byte[] BuildAnswer(MockAnswer answer)
    {
        byte[] body = Encoding.UTF8.GetBytes(answer.Body);
        string location = answer.Location is null ? "" : $"Location: {answer.Location}\r\n";
        string head = $"HTTP/1.1 {answer.Status:D} Mock\r\n{location}Content-Length: {body.Length}\r\n"
            + $"Connection: close{HeadEnd}";
        return [.. Encoding.Latin1.GetBytes(head), .. body];
    }

    private sealed record MockAnswer(HttpStatusCode Status, string Body, string? Location);
}

internal sealed record ReceivedRequest(string Line, string? Authorization, string Body);
