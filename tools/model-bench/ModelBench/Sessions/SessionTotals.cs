using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Local;

namespace ModelBench.Sessions;

public sealed class SessionTotals
{
    private readonly Dictionary<SessionModel, TokenCount> _tokens = [];

    private readonly HashSet<WrapperVersion> _versions = [];

    private readonly HashSet<string> _ollamaVersions = new HashSet<string>(StringComparer.Ordinal);

    private readonly List<SessionTime> _times = [];

    private readonly List<LocalLoad> _loads = [];

    private readonly Dictionary<Role, LaunchSurface> _surfaces = [];

    public int Turns { get; private set; }

    public int ServerRequests { get; private set; }

    public IReadOnlyList<WrapperVersion> Versions => [.. _versions];

    public IReadOnlyList<string> OllamaVersions => [.. _ollamaVersions.Order(StringComparer.Ordinal)];

    public IReadOnlyList<SessionTime> Times => [.. _times];

    public IReadOnlyList<LocalLoad> LocalLoads => [.. _loads];

    public IReadOnlyList<RoleSurface> LaunchSurfaces =>
        [.. _surfaces.Select(entry => new RoleSurface(entry.Key, entry.Value))];

    public FirstRequest? FirstRequest { get; private set; }

    public IReadOnlyList<RoleUsage> Usage =>
    [
        .. _tokens
            .GroupBy(entry => new { entry.Key.Role, entry.Key.Model }, entry => entry.Value)
            .Select(group => new RoleUsage(
                group.Key.Role,
                group.Key.Model,
                group.Aggregate((total, tokens) => total.Add(tokens)))),
    ];

    public void Add(Role role, Transcript transcript)
    {
        if (transcript.WrapperVersion.Length > 0)
        {
            _versions.Add(new WrapperVersion(role, transcript.WrapperVersion));
        }

        if (transcript.LaunchSurface is LaunchSurface surface)
        {
            _surfaces.TryAdd(role, surface);
        }

        Turns += transcript.Turns;
        if (transcript.ResultEvent is JsonElement result)
        {
            AddRunningTotal(role, transcript.SessionId, result);
        }
        else
        {
            AddMessages(role, transcript);
        }
    }

    public void AddTime(SessionTime time) => _times.Add(time);

    public void AddLoad(LocalLoad load) => _loads.Add(load);

    public void AddSeenByProxy(ProxyRecord seen)
    {
        _ollamaVersions.Add(seen.OllamaVersion);
        FirstRequest ??= seen.First;
    }

    public void AddServerUsage(Role role, string model, ProxyUsage usage)
    {
        ServerRequests += usage.Requests;
        Turns += usage.Requests;
        SessionModel key = new SessionModel(role, SessionId: "", model);
        TokenCount tokens = TokenCount.Zero with
        {
            Input = usage.Input,
            Output = usage.Output,
            CacheRead = usage.CacheRead,
        };
        _tokens[key] = FindTokens(key).Add(tokens);
    }

    private void AddRunningTotal(Role role, string sessionId, JsonElement result)
    {
        JsonElement models = result.Find("modelUsage");
        IEnumerable<JsonProperty> entries = models.ValueKind == JsonValueKind.Object ? models.EnumerateObject() : [];
        foreach (JsonProperty model in entries)
        {
            SessionModel key = new SessionModel(role, sessionId, model.Name);
            _tokens[key] = FindTokens(key).KeepLargest(ReadTokens(model.Value));
        }
    }

    private void AddMessages(Role role, Transcript transcript)
    {
        foreach (MessageUsage message in transcript.Messages)
        {
            SessionModel key = new SessionModel(role, transcript.SessionId, message.Model);
            _tokens[key] = FindTokens(key).Add(message.Tokens);
        }
    }

    private TokenCount FindTokens(SessionModel key) => _tokens.GetValueOrDefault(key, TokenCount.Zero);

    private static TokenCount ReadTokens(JsonElement usage) =>
        new TokenCount(
            Input: usage.ReadInteger("inputTokens"),
            Output: usage.ReadInteger("outputTokens"),
            CacheWrite: usage.ReadInteger("cacheCreationInputTokens"),
            CacheRead: usage.ReadInteger("cacheReadInputTokens"),
            CostUsd: usage.ReadDecimal("costUSD"),
            IsCostComplete: true);

    private sealed record SessionModel(Role Role, string SessionId, string Model);
}

public sealed record TokenCount(
    long Input,
    long Output,
    long CacheWrite,
    long CacheRead,
    decimal CostUsd,
    bool IsCostComplete)
{
    public static readonly TokenCount Zero = new TokenCount(
        Input: 0,
        Output: 0,
        CacheWrite: 0,
        CacheRead: 0,
        CostUsd: 0,
        IsCostComplete: true);

    public long CountAll() => Input + Output + CacheWrite + CacheRead;

    public TokenCount Add(TokenCount other) =>
        new TokenCount(
            Input: Input + other.Input,
            Output: Output + other.Output,
            CacheWrite: CacheWrite + other.CacheWrite,
            CacheRead: CacheRead + other.CacheRead,
            CostUsd: CostUsd + other.CostUsd,
            IsCostComplete: IsCostComplete && other.IsCostComplete);

    public TokenCount KeepLargest(TokenCount other) =>
        new TokenCount(
            Input: Math.Max(Input, other.Input),
            Output: Math.Max(Output, other.Output),
            CacheWrite: Math.Max(CacheWrite, other.CacheWrite),
            CacheRead: Math.Max(CacheRead, other.CacheRead),
            CostUsd: Math.Max(CostUsd, other.CostUsd),
            IsCostComplete: IsCostComplete && other.IsCostComplete);
}

public sealed record RoleUsage(Role Role, string Model, TokenCount Tokens);

public sealed record WrapperVersion(Role Role, string Version);

public sealed record SessionTime(Role Role, TimeSpan Wall);

public sealed record LocalLoad(
    Role Role,
    string Model,
    int ContextSize,
    long LargestPromptTokens,
    ModelShare? Share,
    bool IsPromptRefused);
