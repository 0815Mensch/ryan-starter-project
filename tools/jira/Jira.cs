#:property PublishAot=false
#:property RestoreLockedMode=true
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Tools;

internal static partial class Jira
{
    private const string SiteVariable = "JIRA_SITE_URL";
    private const string EmailVariable = "JIRA_EMAIL";
    private const string TokenVariable = "JIRA_API_TOKEN";
    private const string Usage =
        "Wrong command or arguments. Usage: search <jql> | move <key> <status> | comment <key> <file>";
    private const string SentenceMarks = ".,;:!?'";
    private const int MostIssues = 50;
    private const int FormatVersion = 1;

    private static readonly UTF8Encoding StrictUtf8 =
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);

    private static readonly Dictionary<char, char> OpeningBrackets =
        new Dictionary<char, char> { [')'] = '(', [']'] = '[', ['}'] = '{' };

    public static async Task<int> Main(string[] arguments)
    {
        try
        {
            PrintLinesWithoutControlCharacters(await RunAsync(arguments));
            return (int)ExitCode.Done;
        }
        catch (ProblemException problem)
        {
            PrintLinesWithoutControlCharacters([problem.Message]);
            return (int)problem.ExitCode;
        }
    }

    private static void PrintLinesWithoutControlCharacters(IReadOnlyList<string> lines)
    {
        foreach (string line in lines)
        {
            string printable = string.Concat(line.ReplaceLineEndings(" ").EnumerateRunes().Where(IsPrintable));
            Console.Write(printable + "\n");
        }
    }

    private static bool IsPrintable(Rune character) => Rune.GetUnicodeCategory(character) is not
        (UnicodeCategory.Control
        or UnicodeCategory.Format
        or UnicodeCategory.LineSeparator
        or UnicodeCategory.ParagraphSeparator);

    private static Task<IReadOnlyList<string>> RunAsync(string[] arguments) => arguments switch
    {
        ["search", string query] => SearchAsync(query),
        ["move", string key, string status] => MoveAsync(ReadKey(key), status),
        ["comment", string key, string file] => CommentAsync(ReadKey(key), ReadLines(file)),
        _ => throw new ProblemException(ExitCode.WrongUsage, Usage),
    };

    private static async Task<IReadOnlyList<string>> SearchAsync(string query)
    {
        using JiraSite site = Connect();
        SearchPage page = await site.GetAsync<SearchPage>(
            $"search/jql?jql={Uri.EscapeDataString(query)}&maxResults={MostIssues}&fields=summary,status");
        if (page is { Issues: [], NextPageToken: null })
        {
            await site.ThrowIfLoginIsRefusedAsync();
            return ["No issue found."];
        }

        IEnumerable<string> lines =
            page.Issues.Select(issue => $"{issue.Key} [{issue.Fields.Status.Name}] {issue.Fields.Summary}");
        string[] moreNote = page.NextPageToken is null ? [] : ["There are more: narrow the search."];
        return [.. lines, .. moreNote];
    }

    private static string ReadKey(string entered) => IssueKey().IsMatch(entered)
        ? entered
        : throw new ProblemException(ExitCode.WrongUsage, $"{entered} is not an issue key like ABC-12.");

    private static async Task<IReadOnlyList<string>> MoveAsync(string key, string status)
    {
        using JiraSite site = Connect();
        MovableIssue issue = await site.GetAsync<MovableIssue>($"issue/{key}?fields=status&expand=transitions");
        string oldStatus = issue.Fields.Status.Name;
        if (IsWanted(issue.Fields.Status))
        {
            return [$"{key} is already {oldStatus}."];
        }

        IEnumerable<string> statuses = issue.Transitions.Select(transition => transition.To.Name).Distinct();
        Transition transition = issue.Transitions
            .Where(candidate => IsWanted(candidate.To))
            .Select(candidate => (Transition?)candidate)
            .FirstOrDefault()
            ?? throw new ProblemException(
                ExitCode.Refused,
                $"{key} cannot go from {oldStatus} to \"{status}\"."
                + $" It can go to: {string.Join(", ", statuses.DefaultIfEmpty("nothing"))}");
        await site.PostAsync($"issue/{key}/transitions", new { transition = new { id = transition.Id } });
        return [$"{key} {oldStatus} -> {transition.To.Name}"];

        bool IsWanted(Status other) => other.Name.Equals(status, StringComparison.OrdinalIgnoreCase);
    }

    private static List<string> ReadLines(string file)
    {
        try
        {
            List<string> lines = File.ReadAllLines(file, StrictUtf8).Where(line => line.Trim().Length > 0).ToList();
            return lines.Count > 0
                ? lines
                : throw new ProblemException(ExitCode.WrongUsage, $"{file} holds no text.");
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new ProblemException(ExitCode.WrongUsage, $"Cannot read {file}: {failure.Message}");
        }
    }

    private static async Task<IReadOnlyList<string>> CommentAsync(string key, List<string> lines)
    {
        using JiraSite site = Connect();
        Document body = new Document(lines.Select(line => new Paragraph(SplitIntoTextParts(line))).ToList());
        JiraSite.Read<AddedComment>(await site.PostAsync($"issue/{key}/comment", new { body }));
        return [$"{key} comment added."];
    }

    private static List<TextPart> SplitIntoTextParts(string line)
    {
        List<TextPart> parts = [];
        int partStart = 0;
        foreach (Match match in Address().Matches(line))
        {
            string address = CutEnd(match.Value);
            if (Uri.TryCreate(address, UriKind.Absolute, out _))
            {
                parts.Add(new TextPart(line[partStart..match.Index]));
                parts.Add(new TextPart(address, [new LinkMark(new LinkTarget(address))]));
                partStart = match.Index + address.Length;
            }
        }

        parts.Add(new TextPart(line[partStart..]));
        return parts.Where(part => part.Text.Length > 0).ToList();
    }

    private static string CutEnd(string address)
    {
        int length = address.Length;
        while (EndsOutsideAddress(address.AsSpan(0, length)))
        {
            length--;
        }

        return address[..length];
    }

    private static bool EndsOutsideAddress(ReadOnlySpan<char> text)
    {
        char end = text[^1];
        return OpeningBrackets.TryGetValue(end, out char opening)
            ? text.Count(opening) < text.Count(end)
            : SentenceMarks.Contains(end);
    }

    private static JiraSite Connect() => new JiraSite(ReadAddress(), ReadLogin());

    private static Uri ReadAddress()
    {
        string site = ReadVariable(SiteVariable);
        _ = Uri.TryCreate(site, UriKind.Absolute, out Uri? address);
        return (site, address) switch
        {
            ("", _) => throw new ProblemException(ExitCode.WrongUsage, $"{SiteVariable} is missing."),
            (_, { Scheme: "https" } or { Scheme: "http", IsLoopback: true }) => address,
            _ => throw new ProblemException(ExitCode.WrongUsage, $"{SiteVariable} is not an https address."),
        };
    }

    private static AuthenticationHeaderValue? ReadLogin()
    {
        string email = ReadVariable(EmailVariable);
        string token = ReadVariable(TokenVariable);
        return (email, token) switch
        {
            ("", "") => null,
            ("", _) => throw new ProblemException(ExitCode.WrongUsage, $"{EmailVariable} is missing."),
            (_, "") => throw new ProblemException(ExitCode.WrongUsage, $"{TokenVariable} is missing."),
            _ => new AuthenticationHeaderValue(
                "Basic",
                Convert.ToBase64String(Encoding.UTF8.GetBytes($"{email}:{token}"))),
        };
    }

    private static string ReadVariable(string name) => Environment.GetEnvironmentVariable(name) ?? "";

    private sealed record SearchPage(IReadOnlyList<Issue> Issues, string? NextPageToken = null);

    [method: JsonConstructor]
    private readonly record struct Issue(string Key, IssueFields Fields);

    private sealed record IssueFields(string Summary, Status Status);

    private sealed record Status(string Name);

    private sealed record MovableIssue(MovableFields Fields, IReadOnlyList<Transition> Transitions);

    private sealed record MovableFields(Status Status);

    [method: JsonConstructor]
    private readonly record struct Transition(string Id, Status To);

    private sealed record Document(IReadOnlyList<Paragraph> Content, string Type = "doc", int Version = FormatVersion);

    private sealed record Paragraph(IReadOnlyList<TextPart> Content, string Type = "paragraph");

    private sealed record TextPart(string Text, IReadOnlyList<LinkMark>? Marks = null, string Type = "text");

    private sealed record LinkMark(LinkTarget Attrs, string Type = "link");

    private sealed record LinkTarget(string Href);

    private sealed record AddedComment(string Id);

    [GeneratedRegex("""https?://[^\s<>"]+""", RegexOptions.IgnoreCase)]
    private static partial Regex Address();

    [GeneratedRegex(@"^[A-Z][A-Z0-9_]*-[0-9]+\z")]
    private static partial Regex IssueKey();
}

internal sealed class JiraSite : IDisposable
{
    private const int SecondsToAnswer = 30;
    private const int RestVersion = 3;

    private static readonly JsonSerializerOptions Shape = new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly HttpClient _client;
    private readonly string _host;

    public JiraSite(Uri address, AuthenticationHeaderValue? login)
    {
        _host = address.Host;
        _client = new HttpClient(
            new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = !address.IsLoopback })
        {
            BaseAddress = new Uri($"{address.GetLeftPart(UriPartial.Path).TrimEnd('/')}/rest/api/{RestVersion}/"),
            Timeout = TimeSpan.FromSeconds(SecondsToAnswer),
        };
        _client.DefaultRequestHeaders.Authorization = login;
    }

    public void Dispose() => _client.Dispose();

    public static T Read<T>(byte[] answer) => Parse<T>(answer)
        ?? throw new ProblemException(ExitCode.Refused, "Jira's answer cannot be understood.");

    public async Task<T> GetAsync<T>(string path) => Read<T>(await SendAsync(HttpMethod.Get, path));

    public Task<byte[]> PostAsync<T>(string path, T body) => SendAsync(
        HttpMethod.Post,
        path,
        new StringContent(JsonSerializer.Serialize(body, Shape), Encoding.UTF8, "application/json"));

    public async Task ThrowIfLoginIsRefusedAsync() =>
        (await ReceiveAsync(HttpMethod.Get, "myself")).Dispose();

    private async Task<byte[]> SendAsync(HttpMethod method, string path, HttpContent? content = null)
    {
        using HttpResponseMessage answer = await ReceiveAsync(method, path, content);
        byte[] body = await answer.Content.ReadAsByteArrayAsync();
        return answer.IsSuccessStatusCode ? body : throw await DescribeErrorAsync(answer.StatusCode, body);
    }

    private async Task<ProblemException> DescribeErrorAsync(HttpStatusCode status, byte[] body)
    {
        if (status is >= HttpStatusCode.BadRequest and < HttpStatusCode.InternalServerError)
        {
            await ThrowIfLoginIsRefusedAsync();
        }

        string message = Parse<ErrorAnswer>(body)?.JoinMessages() ?? "";
        string end = message.Length == 0 ? "." : $": {message}";
        return new ProblemException(ExitCode.Refused, $"Jira answered {(int)status}{end}");
    }

    private async Task<HttpResponseMessage> ReceiveAsync(HttpMethod method, string path, HttpContent? content = null)
    {
        using HttpRequestMessage request = new HttpRequestMessage(method, path) { Content = content };
        try
        {
            HttpResponseMessage answer = await _client.SendAsync(request);
            return answer.StatusCode != HttpStatusCode.Unauthorized
                ? answer
                : throw new ProblemException(ExitCode.Refused, $"The login for {_host} is missing or refused.");
        }
        catch (Exception failure) when (failure is HttpRequestException or TaskCanceledException)
        {
            throw new ProblemException(ExitCode.Refused, Describe(failure));
        }
    }

    private string Describe(Exception failure) => failure switch
    {
        TaskCanceledException => $"No answer from {_host} within {SecondsToAnswer} seconds.",
        HttpRequestException { HttpRequestError: HttpRequestError.ProxyTunnelError, StatusCode: var status } =>
            status == HttpStatusCode.Forbidden
                ? $"The network does not allow {_host}: save a network secret for it."
                : $"The proxy did not connect to {_host} (its answer: {status?.ToString("D") ?? "none"}).",
        _ => $"Cannot reach {_host}: {failure.GetBaseException().Message}",
    };

    private static T? Parse<T>(byte[] body)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body, Shape);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private sealed record ErrorAnswer(
        IReadOnlyList<string>? ErrorMessages = null,
        IReadOnlyDictionary<string, string>? Errors = null,
        string? Message = null)
    {
        public string JoinMessages() =>
            string.Join(' ', [.. ErrorMessages ?? [], .. Errors?.Values ?? [], Message ?? ""]).Trim();
    }
}

public enum ExitCode
{
    Done = 0,
    Refused = 1,
    WrongUsage = 2,
}

public sealed class ProblemException(ExitCode exitCode, string message) : Exception(message)
{
    public ExitCode ExitCode { get; } = exitCode;
}
