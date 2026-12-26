using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Starter.Tests;

internal sealed class MockOllama : IDisposable
{
    public const string FailingPrompt = "please fail";

    private readonly HttpListener _listener = new HttpListener();

    private readonly List<JsonElement> _requests = [];

    private readonly List<string> _paths = [];

    public MockOllama()
    {
        using (TcpListener probe = new TcpListener(IPAddress.Loopback, port: 0))
        {
            probe.Start();
            Url = $"http://127.0.0.1:{((IPEndPoint)probe.LocalEndpoint).Port}";
        }

        _listener.Prefixes.Add($"{Url}/");
        _listener.Start();
        _ = ServeAsync();
    }

    public string Url { get; }

    public IReadOnlyList<JsonElement> Requests => _requests;

    public IReadOnlyList<string> Paths => _paths;

    public string? ReadPrompt(int index) => _requests[index].GetProperty("prompt").GetString();

    public void Dispose() => _listener.Close();

    private async Task ServeAsync()
    {
        while (_listener.IsListening)
        {
            try
            {
                Answer(await _listener.GetContextAsync());
            }
            catch (Exception stopped) when (stopped is HttpListenerException or ObjectDisposedException)
            {
                return;
            }
        }
    }

    private void Answer(HttpListenerContext context)
    {
        using JsonDocument body = JsonDocument.Parse(context.Request.InputStream);
        JsonElement request = body.RootElement.Clone();
        _requests.Add(request);
        _paths.Add(context.Request.Url?.AbsolutePath ?? "");
        string prompt = request.TryGetProperty("prompt", out JsonElement value) ? value.GetString() ?? "" : "";
        bool fails = prompt.Contains(FailingPrompt, StringComparison.Ordinal);
        context.Response.StatusCode = fails ? 404 : 200;
        string answer = fails
            ? JsonSerializer.Serialize(new { error = "model not found" })
            : JsonSerializer.Serialize(new { response = $"answer to: {prompt}" });
        context.Response.Close(Encoding.UTF8.GetBytes(answer), willBlock: true);
    }
}
