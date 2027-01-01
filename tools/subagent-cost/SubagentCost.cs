#:property PublishAot=false
#:property RestoreLockedMode=true
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Tools;

internal static partial class SubagentCost
{
    private const string SessionVariable = "CLAUDE_CODE_SESSION_ID";
    private const string ConfigVariable = "CLAUDE_CONFIG_DIR";
    private const string MadeUpModel = "<synthetic>";
    private const string FastSpeed = "fast";
    private const string LongPromptModel = "claude-haiku-5-5";
    private const int LongPromptAboveTokens = 100_000;
    private const decimal LongPromptFactor = 5m;
    private const decimal FastFactor = 2m;
    private const decimal UsOnlyFactor = 1.1m;
    private const decimal CacheWrite5mFactor = 1.25m;
    private const decimal CacheWrite1hFactor = 2m;
    private const decimal TokensPerPrice = 1_000_000m;

    // USD per million tokens, from https://platform.claude.com/docs/en/about-claude/pricing, read 2026-12-31.
    private static readonly Dictionary<string, Price> Prices = new Dictionary<string, Price>(StringComparer.Ordinal)
    {
        ["claude-fable-5-2"] = new Price(Input: 8m, CacheRead: 0.20m, Output: 40m),
        ["claude-fable-5-1"] = new Price(Input: 10m, CacheRead: 0.25m, Output: 50m),
        ["claude-fable-5"] = new Price(Input: 10m, CacheRead: 1m, Output: 50m),
        ["claude-mythos-5-2"] = new Price(Input: 8m, CacheRead: 0.20m, Output: 40m),
        ["claude-mythos-5-1"] = new Price(Input: 10m, CacheRead: 0.25m, Output: 50m),
        ["claude-mythos-5"] = new Price(Input: 10m, CacheRead: 1m, Output: 50m),
        ["claude-opus-5-6"] = new Price(Input: 4m, CacheRead: 0.20m, Output: 20m),
        ["claude-opus-5-5"] = new Price(Input: 4m, CacheRead: 0.20m, Output: 20m),
        ["claude-opus-5"] = new Price(Input: 5m, CacheRead: 0.50m, Output: 25m),
        ["claude-opus-4-8"] = new Price(Input: 5m, CacheRead: 0.50m, Output: 25m),
        ["claude-opus-4-7"] = new Price(Input: 5m, CacheRead: 0.50m, Output: 25m),
        ["claude-opus-4-6"] = new Price(Input: 5m, CacheRead: 0.50m, Output: 25m),
        ["claude-opus-4-5"] = new Price(Input: 5m, CacheRead: 0.50m, Output: 25m),
        ["claude-sonnet-5-6"] = new Price(Input: 2m, CacheRead: 0.10m, Output: 10m),
        ["claude-sonnet-5-5"] = new Price(Input: 2m, CacheRead: 0.10m, Output: 10m),
        ["claude-sonnet-5"] = new Price(Input: 2m, CacheRead: 0.20m, Output: 10m),
        ["claude-sonnet-4-6"] = new Price(Input: 3m, CacheRead: 0.30m, Output: 15m),
        [LongPromptModel] = new Price(Input: 0.10m, CacheRead: 0.01m, Output: 0.50m),
        ["claude-haiku-4-5"] = new Price(Input: 1m, CacheRead: 0.10m, Output: 5m),
    };

    private static readonly HashSet<string> FastModeModels = new HashSet<string>(StringComparer.Ordinal)
    {
        "claude-fable-5-2",
        "claude-mythos-5-2",
        "claude-opus-5-6",
        "claude-opus-5-5",
        "claude-opus-5",
    };

    private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public static int Main()
    {
        string? session = Environment.GetEnvironmentVariable(SessionVariable);
        if (string.IsNullOrEmpty(session))
        {
            return Fail($"{SessionVariable} is not set: run this in a Claude Code session");
        }

        string projects = Path.Combine(FindConfigFolder(), "projects");
        string[] folders = Directory.Exists(projects) ? Directory.GetDirectories(projects) : [];
        string[] mainTranscripts =
            [.. folders.Select(folder => Path.Combine(folder, $"{session}.jsonl")).Where(File.Exists)];
        if (mainTranscripts is [])
        {
            return Fail($"No transcript of session '{session}' ({SessionVariable}) under {projects}");
        }

        HashSet<string> chargedCalls = new HashSet<string>(StringComparer.Ordinal);
        Bill main = Charge(mainTranscripts, chargedCalls);
        Bill subagents = new Bill();
        foreach (string transcript in FindSubagentTranscripts(folders, session))
        {
            Bill bill = Charge([transcript], chargedCalls);
            Print($"{Path.GetFileNameWithoutExtension(transcript)} {bill.Models}: {bill.Sum}");
            subagents.Add(bill);
        }

        Print($"subagents: {subagents.Sum}");
        Print($"main {main.Models}: {main.Sum}");
        main.Add(subagents);
        Print($"session: {main.Sum}");
        return 0;
    }

    private static void Print(string line) => Console.Write($"{line}\n");

    private static int Fail(string reason)
    {
        Console.Error.Write($"{reason}\n");
        return 1;
    }

    private static string FindConfigFolder() =>
        Environment.GetEnvironmentVariable(ConfigVariable)
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");

    private static IEnumerable<string> FindSubagentTranscripts(string[] projectFolders, string session) =>
        projectFolders
            .Select(folder => Path.Combine(folder, session, "subagents"))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "agent-*.jsonl", SearchOption.AllDirectories))
            .Order(StringComparer.Ordinal);

    private static Bill Charge(string[] transcripts, HashSet<string> chargedCalls)
    {
        Bill bill = new Bill();
        foreach (Message call in transcripts.SelectMany(ReadCalls).Where(call => chargedCalls.Add(call.Id)))
        {
            bill.Add(call);
        }

        return bill;
    }

    private static IEnumerable<Message> ReadCalls(string transcript) =>
        File.ReadAllText(transcript)
            .Split('\n')[..^1]
            .Select(text => JsonSerializer.Deserialize<Line>(text, JsonOptions) ?? throw Unreadable(transcript))
            .Where(line => string.Equals(line.Type, "assistant", StringComparison.Ordinal))
            .Select(line => line.Message.Deserialize<Message>(JsonOptions) ?? throw Unreadable(transcript))
            .Where(call => !string.Equals(call.Model, MadeUpModel, StringComparison.Ordinal))
            .GroupBy(call => call.Id, StringComparer.Ordinal)
            .Select(lines => lines.Last());

    private static InvalidDataException Unreadable(string transcript) =>
        new InvalidDataException($"{transcript} holds a line or message that is null");

    private static bool TryPrice(Message call, out decimal usd)
    {
        string model = DateSuffix().Replace(call.Model, "");
        Usage usage = call.Usage;
        usd = 0;
        if (!Prices.TryGetValue(model, out Price? price) || (usage.IsFast && !FastModeModels.Contains(model)))
        {
            return false;
        }

        long oneHourWriteTokens = usage.CacheCreation?.OneHourTokens ?? 0;
        long fiveMinuteWriteTokens = usage.CacheCreationInputTokens - oneHourWriteTokens;
        decimal inputTokens = usage.InputTokens
            + (fiveMinuteWriteTokens * CacheWrite5mFactor)
            + (oneHourWriteTokens * CacheWrite1hFactor);
        decimal standard = (inputTokens * price.Input)
            + (usage.CacheReadInputTokens * price.CacheRead)
            + (usage.OutputTokens * price.Output);
        usd = standard / TokensPerPrice * FindFactor(model, usage);
        return true;
    }

    private static decimal FindFactor(string model, Usage usage)
    {
        long promptTokens = usage.InputTokens + usage.CacheCreationInputTokens + usage.CacheReadInputTokens;
        bool isLong = string.Equals(model, LongPromptModel, StringComparison.Ordinal)
            && promptTokens > LongPromptAboveTokens;
        decimal lengthFactor = isLong ? LongPromptFactor : 1;
        decimal speedFactor = usage.IsFast ? FastFactor : 1;
        decimal regionFactor = string.Equals(usage.InferenceGeo, "us", StringComparison.Ordinal) ? UsOnlyFactor : 1;
        return lengthFactor * speedFactor * regionFactor;
    }

    [GeneratedRegex(@"-\d{8}$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex DateSuffix();

    private sealed class Bill
    {
        private readonly SortedSet<string> _models = new SortedSet<string>(StringComparer.Ordinal);
        private readonly SortedSet<string> _unpriced = new SortedSet<string>(StringComparer.Ordinal);
        private decimal _usd;

        public string Models => string.Join(", ", _models);

        public string Sum
        {
            get
            {
                string usd = _usd.ToString("0.0000", CultureInfo.InvariantCulture);
                return _unpriced.Count == 0 ? $"${usd}" : $"${usd} (not priced: {string.Join(", ", _unpriced)})";
            }
        }

        public void Add(Message call)
        {
            _models.Add(call.Model);
            if (TryPrice(call, out decimal usd))
            {
                _usd += usd;
            }
            else
            {
                _unpriced.Add(call.Usage.IsFast ? $"{call.Model} {FastSpeed}" : call.Model);
            }
        }

        public void Add(Bill other)
        {
            _usd += other._usd;
            _unpriced.UnionWith(other._unpriced);
        }
    }

    private sealed record Price(decimal Input, decimal CacheRead, decimal Output);

    private sealed record Line(string? Type, JsonElement Message);

    private sealed record Message(string Id, string Model, Usage Usage);

    private sealed record Usage(
        long InputTokens,
        long CacheCreationInputTokens,
        long CacheReadInputTokens,
        long OutputTokens,
        CacheCreation? CacheCreation,
        string? Speed,
        string? InferenceGeo)
    {
        public bool IsFast => string.Equals(Speed, FastSpeed, StringComparison.Ordinal);
    }

    private sealed record CacheCreation(
        [property: JsonPropertyName("ephemeral_1h_input_tokens")] long OneHourTokens);
}
