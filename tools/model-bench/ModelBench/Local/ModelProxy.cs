using System.Diagnostics;
using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelBench.Sandbox;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Local;

public sealed class ModelProxy : IAsyncDisposable
{
    private const int ChunkBytes = 16 * 1024;

    private static readonly JsonDocumentOptions UniqueNames =
        new JsonDocumentOptions { AllowDuplicateProperties = false };

    private readonly ProxySettings _settings;

    private readonly ProxyTally _tally;

    private readonly RequestLog _log = new RequestLog();

    private readonly WebApplication _application;

    private readonly SemaphoreSlim _free = new SemaphoreSlim(ProxySettings.RequestsAtOnce);

    private readonly SemaphoreSlim _freeForLarge = new SemaphoreSlim(initialCount: 1);

    private readonly CancellationTokenSource _ended = new CancellationTokenSource();

    private readonly HttpClient _server = new HttpClient(new SocketsHttpHandler { UseProxy = false })
    {
        Timeout = Timeout.InfiniteTimeSpan,
    };

    private ModelProxy(WebApplication application, ProxySettings settings)
    {
        _application = application;
        _settings = settings;
        _tally = new ProxyTally(settings.ContextSize);
    }

    public Uri Address => new Uri(_application.Urls.First());

    public CancellationToken Ended => _ended.Token;

    public ProxyUsage Usage => _tally.Usage;

    public FirstRequest? FirstRequest => _log.First;

    public IReadOnlyList<string> RequestLines => _log.Lines;

    public IReadOnlyList<ReviewPass> Reviews => _tally.Reviews;

    public static Task<ModelProxy> StartAsync(Uri server, ModelChoice model, int contextSize, RequestCap cap) =>
        StartAsync(new ProxySettings(server, model, contextSize, cap), SandboxNetwork.ModelProxyPort);

    public static async Task<ModelProxy> StartAsync(ProxySettings settings, int port)
    {
        WebApplicationBuilder builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, port);
            options.Limits.MaxConcurrentConnections = ProxySettings.MaxConnections;
            options.Limits.MaxRequestBodySize = settings.RequestLimit;
        });
        builder.Services.AddSingleton<IHostLifetime, UnwatchedLifetime>();
        WebApplication application = builder.Build();
        ModelProxy proxy = new ModelProxy(application, settings);
        application.Run(proxy.HandleAndLogAsync);
        await application.StartAsync();
        return proxy;
    }

    public Task StopAtOnceAsync() => _application.StopAsync(new CancellationToken(canceled: true));

    public async ValueTask DisposeAsync()
    {
        await _application.DisposeAsync();
        _server.Dispose();
        _free.Dispose();
        _freeForLarge.Dispose();
        _ended.Dispose();
    }

    private async Task HandleAndLogAsync(HttpContext context)
    {
        long startedAt = Stopwatch.GetTimestamp();
        try
        {
            await HandleAsync(context);
        }
        finally
        {
            _log.Add(context, Stopwatch.GetElapsedTime(startedAt));
            if (_tally.Usage.Stop != ProxyStop.None)
            {
                await _ended.CancelAsync();
            }
        }
    }

    private async Task HandleAsync(HttpContext context)
    {
        ModelApi api = ProxyRules.FindApi(context.Request.Path);
        if (context.Request.Headers.Origin.Count > 0)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
        }
        else if (HttpMethods.IsPost(context.Request.Method) && api != ModelApi.None)
        {
            await ForwardWhenFreeAsync(context, api);
        }
        else if (HttpMethods.IsGet(context.Request.Method) && context.Request.Path == "/health")
        {
            await context.Response.WriteAsync("ok");
        }
        else
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
        }
    }

    private async Task ForwardWhenFreeAsync(HttpContext context, ModelApi api)
    {
        bool isSmall = context.Request.ContentLength <= ProxySettings.LargeRequestBytes;
        SemaphoreSlim free = isSmall ? _free : _freeForLarge;
        await free.WaitAsync(context.RequestAborted);
        try
        {
            await ForwardUnlessCapReachedAsync(context, api);
        }
        finally
        {
            free.Release();
        }
    }

    private Task ForwardUnlessCapReachedAsync(HttpContext context, ModelApi api) =>
        _tally.FindReachedCap(_settings.Cap) switch
        {
            ReachedCap.Turns => RefuseAsync(context, "The cap of requests of this session is reached."),
            ReachedCap.ErrorsInARow => RefuseAsync(context, "The model server failed too often in a row."),
            _ => ForwardAsync(context, api),
        };

    private async Task ForwardAsync(HttpContext context, ModelApi api)
    {
        Task answered = await ReadCallAsync(context.Request) switch
        {
            TooLarge => RefuseTooLargeAsync(context),
            // Another request may have reached the cap while this one was read.
            CallRead read when _tally.CountRequest(_settings.Cap) =>
                PassOnAsync(context, api, ProxyRules.Rewrite(api, read.Call, _settings.Model)),
            CallRead => ForwardUnlessCapReachedAsync(context, api),
            _ => RefuseAsync(context, "The request is no JSON object."),
        };
        await answered;
    }

    private static async Task<IRequestRead> ReadCallAsync(HttpRequest request)
    {
        try
        {
            return await JsonNode.ParseAsync(request.Body, documentOptions: UniqueNames) is JsonObject call
                ? new CallRead(call)
                : new NoCall();
        }
        catch (JsonException)
        {
            return new NoCall();
        }
        catch (BadHttpRequestException exception)
            when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return new TooLarge();
        }
    }

    private Task RefuseTooLargeAsync(HttpContext context)
    {
        _tally.AddTooLargeRequest();
        return RefuseAsync(context, $"prompt is too long: the request has more than {_settings.RequestLimit} bytes");
    }

    private static Task RefuseAsync(HttpContext context, string message)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return context.Response.WriteAsJsonAsync(
            new { type = "error", error = new { type = "invalid_request_error", message } });
    }

    private async Task PassOnAsync(HttpContext context, ModelApi api, JsonObject call)
    {
        _log.SeePassedOn(api, call);
        string review = _tally.SeeConversationAndHashReviewPrompt(call);
        Uri target = new Uri(_settings.Server, context.Request.Path.Value + context.Request.QueryString.Value);
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, target);
        request.Content = new StringContent(call.ToJsonString(), Encoding.UTF8, MediaTypeNames.Application.Json);
        try
        {
            using HttpResponseMessage answer = await _server.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                context.RequestAborted);
            await RelayAsync(context, api, answer, review);
        }
        catch (HttpRequestException)
        {
            _tally.AddUnreachable();
            context.Response.StatusCode = StatusCodes.Status502BadGateway;
        }
    }

    private async Task RelayAsync(
        HttpContext context,
        ModelApi api,
        HttpResponseMessage answer,
        string review)
    {
        context.Response.StatusCode = (int)answer.StatusCode;
        context.Response.ContentType = answer.Content.Headers.ContentType?.ToString();
        using MemoryStream seen = new MemoryStream();
        AnswerEnd end = AnswerEnd.LeftByReader;
        try
        {
            end = await CopyAsync(answer.Content, context, seen, _settings.AnswerLimit);
        }
        catch (IOException) when (!context.RequestAborted.IsCancellationRequested)
        {
            end = AnswerEnd.BrokenOffByServer;
        }
        finally
        {
            ModelAnswer read = AnswerReader.Read(api, answer, Encoding.UTF8.GetString(seen.ToArray()));
            _tally.Add(read.EndedAs(end));
            _tally.SeeAnswer(review, read.Text);
            if (answer.IsSuccessStatusCode)
            {
                context.Features.Set(read);
            }
        }

        if (end is AnswerEnd.AboveLimit or AnswerEnd.BrokenOffByServer)
        {
            context.Abort();
        }
    }

    private static async Task<AnswerEnd> CopyAsync(
        HttpContent answer,
        HttpContext context,
        MemoryStream seen,
        int limit)
    {
        await using Stream source = await answer.ReadAsStreamAsync(context.RequestAborted);
        byte[] chunk = new byte[ChunkBytes];
        int length = await source.ReadAsync(chunk, context.RequestAborted);
        while (length > 0 && seen.Length + length <= limit)
        {
            await seen.WriteAsync(chunk.AsMemory(0, length), context.RequestAborted);
            await context.Response.Body.WriteAsync(chunk.AsMemory(0, length), context.RequestAborted);
            await context.Response.Body.FlushAsync(context.RequestAborted);
            length = await source.ReadAsync(chunk, context.RequestAborted);
        }

        return length == 0 ? AnswerEnd.Whole : AnswerEnd.AboveLimit;
    }

    private interface IRequestRead;

    private sealed record CallRead(JsonObject Call) : IRequestRead;

    private sealed record NoCall : IRequestRead;

    private sealed record TooLarge : IRequestRead;

    // The default lifetime would take Ctrl+C from the runner.
    private sealed class UnwatchedLifetime : IHostLifetime
    {
        public Task WaitForStartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}

public sealed record ProxySettings(Uri Server, ModelChoice Model, int ContextSize, RequestCap Cap)
{
    public const int UsualAnswerLimit = 64 * 1024 * 1024;

    public const int UsualRequestLimit = 8 * 1024 * 1024;

    public const int MaxConnections = 128;

    public const int RequestsAtOnce = 8;

    public const int LargeRequestBytes = 1024 * 1024;

    public const int MaxReviews = 1000;

    public int AnswerLimit { get; init; } = UsualAnswerLimit;

    public int RequestLimit { get; init; } = UsualRequestLimit;
}
