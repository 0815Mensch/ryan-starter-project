using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tools;

internal sealed class JiraSite : IDisposable
{
    public const string TimeLimitVariable = "JIRA_SECONDS_TO_ANSWER";

    private const int DefaultSeconds = 30;
    private const int LeastSeconds = 1;
    private const int MostSeconds = 3600;
    private const int RestVersion = 3;

    private static readonly JsonSerializerOptions Shape = new JsonSerializerOptions(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly HttpClient _client;
    private readonly string _host;

    public JiraSite(Uri address, AuthenticationHeaderValue? login, TimeSpan timeLimit)
    {
        _host = address.Host;
        _client = new HttpClient(
            new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = !address.IsLoopback })
        {
            BaseAddress = new Uri($"{address.GetLeftPart(UriPartial.Path).TrimEnd('/')}/rest/api/{RestVersion}/"),
            Timeout = timeLimit,
        };
        _client.DefaultRequestHeaders.Authorization = login;
    }

    public static TimeSpan ReadTimeLimit(string? setting)
    {
        if (string.IsNullOrEmpty(setting))
        {
            return TimeSpan.FromSeconds(DefaultSeconds);
        }

        return int.TryParse(setting, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds)
            && seconds is >= LeastSeconds and <= MostSeconds
                ? TimeSpan.FromSeconds(seconds)
                : throw new ProblemException(
                    ExitCode.WrongUsage,
                    $"{TimeLimitVariable} is not a whole number from {LeastSeconds} to {MostSeconds}.");
    }

    public void Dispose() => _client.Dispose();

    public static T Read<T>(byte[] answer) => Parse<T>(answer)
        ?? throw new ProblemException(ExitCode.Refused, "Jira's answer cannot be understood.");

    public async Task<T> GetAsync<T>(string path) => Read<T>(await SendAsync(HttpMethod.Get, path));

    public Task<byte[]> PostAsync<T>(string path, T body) => SendAsync(HttpMethod.Post, path, JsonBody(body));

    public Task<byte[]> PutAsync<T>(string path, T body) => SendAsync(HttpMethod.Put, path, JsonBody(body));

    public async Task ThrowIfLoginIsRefusedAsync() =>
        (await ReceiveAsync(HttpMethod.Get, "myself")).Dispose();

    private static StringContent JsonBody<T>(T body) =>
        new StringContent(JsonSerializer.Serialize(body, Shape), Encoding.UTF8, "application/json");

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
        TaskCanceledException => $"No answer from {_host} within {_client.Timeout.TotalSeconds} seconds.",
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
