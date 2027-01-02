using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ModelBench.Tests.Mocks;

public sealed class MockModelServer : IAsyncDisposable
{
    public const string Model = "gpt-oss:20b";

    public const string Digest = "17052f91a42e";

    public const int ContextSize = 64_000;

    public const long Bytes = 1000;

    public const long GraphicsBytes = 480;

    public const string Version = "0.12.3";

    public const string LastText = "The shelf is mended.";

    private readonly ConcurrentQueue<MockAnswer> _answers;

    private readonly int _loadedContextSize;

    private readonly ConcurrentQueue<ReceivedRequest> _requests = new ConcurrentQueue<ReceivedRequest>();

    private readonly Action<ReceivedRequest> _tell;

    private readonly WebApplication _application;

    private int _toolCalls;

    private MockModelServer(WebApplication application, MockStart start)
    {
        _application = application;
        _answers = new ConcurrentQueue<MockAnswer>(start.Answers);
        _tell = start.Tell;
        _loadedContextSize = start.LoadedContextSize;
    }

    public Uri Address => new Uri(_application.Urls.First());

    public IReadOnlyList<ReceivedRequest> Requests => [.. _requests];

    public static Task<MockModelServer> StartAsync(params MockAnswer[] answers) =>
        ListenAsync(new MockStart(answers, Port: 0, Tell: _ => { }));

    public static async Task<MockModelServer> ListenAsync(MockStart start)
    {
        WebApplicationBuilder builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().ConfigureKestrel(options => options.Listen(IPAddress.Loopback, start.Port));
        builder.Services.AddSingleton<IHostLifetime, UnwatchedLifetime>();
        WebApplication application = builder.Build();
        MockModelServer server = new MockModelServer(application, start);
        application.Run(server.HandleAsync);
        await application.StartAsync();
        return server;
    }

    public void AddAnswer(MockAnswer answer) => _answers.Enqueue(answer);

    public ValueTask DisposeAsync() => _application.DisposeAsync();

    private async Task HandleAsync(HttpContext context)
    {
        using StreamReader reader = new StreamReader(context.Request.Body);
        ReceivedRequest request = new ReceivedRequest(context.Request.Path.Value ?? "", await reader.ReadToEndAsync());
        _requests.Enqueue(request);
        _tell(request);
        Task answered = request.Path switch
        {
            "/api/generate" => LoadAsync(context, request),
            "/api/ps" => ListRunningAsync(context),
            "/api/version" => context.Response.WriteAsJsonAsync(new { version = Version }),
            "/v1/messages" => MockMessagesApi.AnswerAsync(context, request, TakeAnswer()),
            "/v1/responses" => MockResponsesApi.AnswerAsync(context, request, TakeAnswer()),
            _ => RefuseAsync(context, HttpStatusCode.NotFound, "page not found"),
        };
        await answered;
    }

    private MockAnswer TakeAnswer()
    {
        if (!_answers.TryDequeue(out MockAnswer? answer))
        {
            return new TextAnswer(LastText);
        }

        return answer is ToolAnswer tool ? tool with { Number = Interlocked.Increment(ref _toolCalls) } : answer;
    }

    private static Task LoadAsync(HttpContext context, ReceivedRequest request)
    {
        string? model = request.Json.GetProperty("model").GetString();
        return model is Model or "toolshed:latest" or "toolshed"
            ? context.Response.WriteAsJsonAsync(new { model, done = true })
            : RefuseAsync(context, HttpStatusCode.NotFound, $"model '{model}' not found");
    }

    private Task ListRunningAsync(HttpContext context) =>
        context.Response.WriteAsync($$"""
            {"models":[
              {"name":"{{Model}}","digest":"{{Digest}}","context_length":{{_loadedContextSize}},
               "size":{{Bytes}},"size_vram":{{GraphicsBytes}}},
              {"name":"toolshed:latest","digest":"{{Digest}}","context_length":{{_loadedContextSize}},
               "size":{{Bytes}}}
            ]}
            """);

    private static Task RefuseAsync(HttpContext context, HttpStatusCode status, string message)
    {
        context.Response.StatusCode = (int)status;
        return context.Response.WriteAsJsonAsync(new { error = message });
    }

    private sealed class UnwatchedLifetime : IHostLifetime
    {
        public Task WaitForStartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}

public sealed record MockStart(IReadOnlyList<MockAnswer> Answers, int Port, Action<ReceivedRequest> Tell)
{
    public int LoadedContextSize { get; init; } = MockModelServer.ContextSize;
}

public sealed record ReceivedRequest(string Path, string Body)
{
    public JsonElement Json => JsonElement.Parse(Body);
}
