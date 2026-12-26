#:property PublishAot=false
#:property RestoreLockedMode=true
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Tools;

internal static partial class Jira
{
    private const string SiteVariable = "JIRA_SITE_URL";
    private const string EmailVariable = "JIRA_EMAIL";
    private const string TokenVariable = "JIRA_API_TOKEN";
    private const string Usage = "Wrong command or arguments. Usage: search <jql> | move <key> <status>";
    private const int MostIssues = 50;

    public static async Task<int> Main(string[] arguments)
    {
        try
        {
            foreach (string line in await RunAsync(arguments))
            {
                Print(line);
            }

            return (int)ExitCode.Done;
        }
        catch (ProblemException problem)
        {
            Print(problem.Message);
            return (int)problem.ExitCode;
        }
    }

    private static void Print(string line) => Console.Write(string.Concat(line.Where(IsPrintable)) + "\n");

    private static bool IsPrintable(char character) => char.GetUnicodeCategory(character) is not
        (UnicodeCategory.Control
        or UnicodeCategory.Format
        or UnicodeCategory.LineSeparator
        or UnicodeCategory.ParagraphSeparator);

    private static Task<IReadOnlyList<string>> RunAsync(string[] arguments) => arguments switch
    {
        ["search", string query] => SearchAsync(query),
        ["move", string key, string status] => MoveAsync(ReadKey(key), status),
        _ => throw new ProblemException(ExitCode.WrongUsage, Usage),
    };

    private static async Task<IReadOnlyList<string>> SearchAsync(string query)
    {
        using JiraSite site = Connect();
        SearchPage page = await site.GetAsync<SearchPage>(
            $"search/jql?jql={Uri.EscapeDataString(query)}&maxResults={MostIssues}&fields=summary,status");
        List<string> lines =
            page.Issues.Select(issue => $"{issue.Key} [{issue.Fields.Status.Name}] {issue.Fields.Summary}").ToList();
        if (page.NextPageToken is not null)
        {
            lines.Add("There are more: narrow the search.");
        }

        if (lines.Count == 0)
        {
            await site.ThrowIfLoginIsRefusedAsync();
            lines.Add("No issue found.");
        }

        return lines;
    }

    private static string ReadKey(string entered) => IssueKey().IsMatch(entered)
        ? entered
        : throw new ProblemException(ExitCode.WrongUsage, $"{entered} is not an issue key like ABC-12.");

    private static async Task<IReadOnlyList<string>> MoveAsync(string key, string status)
    {
        using JiraSite site = Connect();
        MovableIssue issue = await site.GetAsync<MovableIssue>($"issue/{key}?fields=status&expand=transitions");
        string oldStatus = issue.Fields.Status.Name;
        if (oldStatus.Equals(status, StringComparison.OrdinalIgnoreCase))
        {
            return [$"{key} is already {oldStatus}."];
        }

        Transition? transition = issue.Transitions.FirstOrDefault(
            possible => possible.To.Name.Equals(status, StringComparison.OrdinalIgnoreCase));
        if (transition is null)
        {
            IEnumerable<string> statuses = issue.Transitions.Select(possible => possible.To.Name).Distinct();
            throw new ProblemException(
                ExitCode.Refused,
                $"{key} cannot go from {oldStatus} to \"{status}\"."
                + $" It can go to: {string.Join(", ", statuses.DefaultIfEmpty("nothing"))}");
        }

        await site.PostAsync($"issue/{key}/transitions", new { transition = new { id = transition.Id } });
        return [$"{key} {oldStatus} -> {transition.To.Name}"];
    }

    private static JiraSite Connect()
    {
        string site = ReadVariable(SiteVariable);
        if (site.Length == 0)
        {
            throw new ProblemException(ExitCode.WrongUsage, $"{SiteVariable} is missing.");
        }

        bool isAddress = Uri.TryCreate(site, UriKind.Absolute, out Uri? address);
        if (!isAddress || address is not ({ Scheme: "https" } or { Scheme: "http", IsLoopback: true }))
        {
            throw new ProblemException(ExitCode.WrongUsage, $"{SiteVariable} is not an https address.");
        }

        return new JiraSite(address, ReadLogin());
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

    private sealed record Issue(string Key, IssueFields Fields);

    private sealed record IssueFields(string Summary, Status Status);

    private sealed record Status(string Name);

    private sealed record MovableIssue(MovableFields Fields, IReadOnlyList<Transition> Transitions);

    private sealed record MovableFields(Status Status);

    private sealed record Transition(string Id, Status To);

    [GeneratedRegex(@"^[A-Z][A-Z0-9_]*-[0-9]+\z")]
    private static partial Regex IssueKey();
}

internal sealed class JiraSite : IDisposable
{
    private const int SecondsToAnswer = 30;

    private static readonly JsonSerializerOptions Strict = new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly HttpClient _client;
    private readonly string _host;

    public JiraSite(Uri address, AuthenticationHeaderValue? login)
    {
        _host = address.Host;
        SocketsHttpHandler handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = !address.IsLoopback,
        };
        _client = new HttpClient(handler)
        {
            BaseAddress = new Uri($"{address.GetLeftPart(UriPartial.Path).TrimEnd('/')}/rest/api/3/"),
            Timeout = TimeSpan.FromSeconds(SecondsToAnswer),
        };
        _client.DefaultRequestHeaders.Authorization = login;
    }

    public void Dispose() => _client.Dispose();

    public async Task<T> GetAsync<T>(string path)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, path);
        return Parse<T>(await SendAsync(request))
            ?? throw new ProblemException(ExitCode.Refused, "Jira's answer cannot be understood.");
    }

    public async Task PostAsync<T>(string path, T body)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json"),
        };
        await SendAsync(request);
    }

    public async Task ThrowIfLoginIsRefusedAsync()
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, "myself");
        using HttpResponseMessage answer = await ReceiveAsync(request);
        ThrowIfUnauthorized(answer);
    }

    private async Task<byte[]> SendAsync(HttpRequestMessage request)
    {
        using HttpResponseMessage answer = await ReceiveAsync(request);
        byte[] body = await answer.Content.ReadAsByteArrayAsync();
        if (answer.IsSuccessStatusCode)
        {
            return body;
        }

        ThrowIfUnauthorized(answer);
        if ((int)answer.StatusCode is >= 400 and < 500)
        {
            await ThrowIfLoginIsRefusedAsync();
        }

        string message = string.Join(' ', Parse<ErrorAnswer>(body)?.ListMessages() ?? []);
        string end = message.Length == 0 ? "." : $": {message}";
        throw new ProblemException(ExitCode.Refused, $"Jira answered {(int)answer.StatusCode}{end}");
    }

    private async Task<HttpResponseMessage> ReceiveAsync(HttpRequestMessage request)
    {
        try
        {
            return await _client.SendAsync(request);
        }
        catch (HttpRequestException failure)
        {
            throw new ProblemException(ExitCode.Refused, Describe(failure));
        }
        catch (TaskCanceledException)
        {
            throw new ProblemException(
                ExitCode.Refused,
                $"No answer from {_host} within {SecondsToAnswer} seconds.");
        }
    }

    private string Describe(HttpRequestException failure) => failure switch
    {
        { HttpRequestError: HttpRequestError.ProxyTunnelError, StatusCode: HttpStatusCode.Forbidden } =>
            $"The network does not allow {_host}: save a network secret for it.",
        { HttpRequestError: HttpRequestError.ProxyTunnelError, StatusCode: HttpStatusCode status } =>
            $"The proxy did not connect to {_host}. It answered {(int)status}.",
        { HttpRequestError: HttpRequestError.ProxyTunnelError } => $"The proxy did not connect to {_host}.",
        _ => $"Cannot reach {_host}: {failure.GetBaseException().Message}",
    };

    private void ThrowIfUnauthorized(HttpResponseMessage answer)
    {
        if (answer.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new ProblemException(ExitCode.Refused, $"The login for {_host} is missing or refused.");
        }
    }

    private static T? Parse<T>(byte[] body)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body, Strict);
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
        public IEnumerable<string> ListMessages() =>
            [.. ErrorMessages ?? [], .. Errors?.Values ?? [], .. Message is null ? [] : new[] { Message }];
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
