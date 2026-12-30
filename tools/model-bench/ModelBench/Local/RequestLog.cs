using System.Globalization;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;

namespace ModelBench.Local;

internal sealed class RequestLog
{
    private const string NoTokens = "-";

    private readonly Lock _lock = new Lock();

    private readonly List<string> _lines = [];

    private FirstRequest? _first;

    public FirstRequest? First
    {
        get
        {
            lock (_lock)
            {
                return _first;
            }
        }
    }

    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (_lock)
            {
                return [.. _lines];
            }
        }
    }

    public void SeePassedOn(ModelApi api, JsonObject call)
    {
        lock (_lock)
        {
            _first ??= FirstRequest.Of(api, call);
        }
    }

    public void Add(HttpContext context, TimeSpan elapsed)
    {
        ModelAnswer? answer = context.Features.Get<ModelAnswer>();
        bool isLeft = answer is null
            && context.RequestAborted.IsCancellationRequested
            && !context.Response.HasStarted;
        string[] fields =
        [
            context.Request.Path.ToUriComponent(),
            answer is null ? NoTokens : Format(answer.PromptTokens),
            answer is null ? NoTokens : Format(answer.Output),
            Format((long)elapsed.TotalMilliseconds),
            Format(isLeft ? StatusCodes.Status499ClientClosedRequest : context.Response.StatusCode),
        ];
        lock (_lock)
        {
            _lines.Add(string.Join('\t', fields));
        }
    }

    private static string Format(long number) => number.ToString(CultureInfo.InvariantCulture);
}

public sealed record ProxyRecord(FirstRequest? First, IReadOnlyList<string> RequestLines, string OllamaVersion);
