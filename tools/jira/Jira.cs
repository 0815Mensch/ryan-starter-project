#:property PublishAot=false
#:property RestoreLockedMode=true
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tools;

internal static class Jira
{
    private const string SiteVariable = "JIRA_SITE_URL";
    private const string EmailVariable = "JIRA_EMAIL";
    private const string TokenVariable = "JIRA_API_TOKEN";
    private const string Usage = "Wrong command or arguments. Usage: search <jql>";
    private const int MostIssues = 50;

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
}

internal sealed class JiraSite : IDisposable
{
    private const int SecondsToAnswer = 30;
    private const int RestVersion = 3;

    private static readonly JsonSerializerOptions Shape = new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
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

    public async Task<T> GetAsync<T>(string path) => Parse<T>(await SendAsync(path))
        ?? throw new ProblemException(ExitCode.Refused, "Jira's answer cannot be understood.");

    public async Task ThrowIfLoginIsRefusedAsync() => (await ReceiveAsync("myself")).Dispose();

    private async Task<byte[]> SendAsync(string path)
    {
        using HttpResponseMessage answer = await ReceiveAsync(path);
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

    private async Task<HttpResponseMessage> ReceiveAsync(string path)
    {
        try
        {
            HttpResponseMessage answer = await _client.GetAsync(path);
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
