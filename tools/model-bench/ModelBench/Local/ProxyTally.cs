using System.Text.Json.Nodes;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Local;

internal sealed class ProxyTally(int contextSize)
{
    private readonly Lock _lock = new Lock();

    private readonly Dictionary<string, int> _reviewsByHash = new Dictionary<string, int>(StringComparer.Ordinal);

    private readonly List<ReviewPass> _reviews = [];

    private ProxyUsage _usage = ProxyUsage.None;

    private int _errorsInARow;

    public ProxyUsage Usage
    {
        get
        {
            lock (_lock)
            {
                return _usage;
            }
        }
    }

    public IReadOnlyList<ReviewPass> Reviews
    {
        get
        {
            lock (_lock)
            {
                return [.. _reviews];
            }
        }
    }

    public string SeeConversationAndHashReviewPrompt(JsonObject call)
    {
        string review = "";
        foreach (string prompt in ReadOpeningTexts(call["messages"] ?? call["input"]).Where(ReviewPrompt.OpensAReview))
        {
            string kind = ReviewPrompt.ReadKind(prompt);
            if (kind.Length > 0)
            {
                review = CodeChange.HashText(prompt);
                CountOnce(review, kind);
            }
        }

        return review;
    }

    public void SeeAnswer(string review, string answer)
    {
        ReviewVerdict verdict = ReviewVerdicts.FindLast(answer);
        lock (_lock)
        {
            if (verdict != ReviewVerdict.Unreadable && _reviewsByHash.TryGetValue(review, out int number))
            {
                _reviews[number] = _reviews[number] with { Verdict = verdict };
            }
        }
    }

    public ReachedCap FindReachedCap(RequestCap cap)
    {
        lock (_lock)
        {
            if (cap is AtMost limit && _errorsInARow >= limit.ErrorsInARow)
            {
                return ReachedCap.ErrorsInARow;
            }

            if (cap is AtMost most && _usage.Requests >= most.Requests)
            {
                Stop(ProxyStop.TurnCap);
                return ReachedCap.Turns;
            }

            return ReachedCap.None;
        }
    }

    public bool CountRequest(RequestCap cap)
    {
        lock (_lock)
        {
            bool isCounted = FindReachedCap(cap) == ReachedCap.None;
            _usage = isCounted ? _usage with { Requests = _usage.Requests + 1 } : _usage;
            return isCounted;
        }
    }

    public void Add(ModelAnswer answer)
    {
        lock (_lock)
        {
            _usage = _usage with
            {
                Input = _usage.Input + answer.Input,
                Output = _usage.Output + answer.Output,
                CacheRead = _usage.CacheRead + answer.CacheRead,
                LargestPromptTokens = Math.Max(_usage.LargestPromptTokens, answer.PromptTokens),
                HasServerError = _usage.HasServerError || answer.HasError,
                IsPromptRefused = _usage.IsPromptRefused || answer.IsPromptRefused,
                HasAnswered = _usage.HasAnswered || (answer.IsWhole && !answer.HasError && !answer.IsTooLong),
            };
            RememberLastEnd(answer);
            if (answer.IsTooLong || answer.PromptTokens + answer.Output >= contextSize)
            {
                Stop(ProxyStop.ContextLimit);
            }
        }
    }

    public void AddTooLargeRequest()
    {
        lock (_lock)
        {
            Stop(ProxyStop.ContextLimit);
        }
    }

    public void AddUnreachable()
    {
        lock (_lock)
        {
            Stop(ProxyStop.Unreachable);
        }
    }

    private void CountOnce(string hash, string kind)
    {
        lock (_lock)
        {
            bool isNewPrompt = _reviews.Count < ProxySettings.MaxReviews && _reviewsByHash.TryAdd(hash, _reviews.Count);
            if (isNewPrompt)
            {
                _reviews.Add(new ReviewPass(kind, ReviewVerdict.Unreadable));
            }
        }
    }

    private static IEnumerable<string> ReadOpeningTexts(JsonNode? history) =>
        history switch
        {
            JsonArray items => items
                .OfType<JsonObject>()
                .TakeWhile(item => !IsFromTheModel(item))
                .Where(item => ReadString(item["role"]) == "user")
                .SelectMany(ReadContent),
            _ => [ReadString(history)],
        };

    private static bool IsFromTheModel(JsonObject item) =>
        ReadString(item["role"]) == "assistant" || ReadString(item["type"]) is "reasoning" or "function_call";

    private static IEnumerable<string> ReadContent(JsonObject message) =>
        message["content"] switch
        {
            JsonArray blocks => blocks.OfType<JsonObject>().Select(block => ReadString(block["text"])),
            JsonNode content => [ReadString(content)],
            _ => [],
        };

    private static string ReadString(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue(out string? text) ? text : "";

    private void RememberLastEnd(ModelAnswer answer)
    {
        if (answer.HasError || answer.IsWhole)
        {
            _errorsInARow = answer.HasError ? _errorsInARow + 1 : 0;
            _usage = _usage with { HasCrashedLast = answer.IsCrash };
        }
    }

    private void Stop(ProxyStop stop)
    {
        if (_usage.Stop == ProxyStop.None)
        {
            _usage = _usage with { Stop = stop };
        }
    }
}

internal enum ReachedCap
{
    None,
    Turns,
    ErrorsInARow,
}
