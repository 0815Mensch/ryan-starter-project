using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using ModelBench.Copies;

namespace ModelBench.Sessions;

public sealed class LaunchCheck(ISessionRunner sessions, TextWriter output)
{
    public const string Option = "--check-launch";

    public const string SystemFile = "launch-system.txt";

    public const string ToolsFile = "launch-tools.json";

    private static readonly TimeSpan SessionLimit = TimeSpan.FromMinutes(1);

    public async Task RunAsync(string resultsFolder)
    {
        using TemporaryFolder folder = TemporaryFolder.Create("launch");
        await using LaunchListener listener = await LaunchListener.StartAsync();
        SessionRun run = await sessions.RunAsync(CreateRequest(folder.Path, listener.Address));
        if (run.LaunchDifference.Length > 0)
        {
            throw new InvalidOperationException(run.LaunchDifference);
        }

        string request = listener.FirstRequest
            ?? throw new InvalidOperationException($"Claude Code sent no request. {run.Process.Errors.Trim()}");
        LaunchText text = LaunchText.Read(request, folder.Path);
        Directory.CreateDirectory(resultsFolder);
        await File.WriteAllTextAsync(Path.Combine(resultsFolder, SystemFile), text.System);
        await File.WriteAllTextAsync(Path.Combine(resultsFolder, ToolsFile), text.Tools);
        await output.WriteLineAsync($"Claude Code {run.Transcript.WrapperVersion}");
        await output.WriteLineAsync($"System text: {Hash(text.System)}");
        await output.WriteLineAsync($"Tools:       {Hash(text.Tools)}");
        await output.WriteLineAsync($"Both texts are in {resultsFolder}. Do not commit them.");
    }

    private static SessionRequest CreateRequest(string folder, string address)
    {
        const string loopback = "127.0.0.1";
        string copy = Directory.CreateDirectory(Path.Combine(folder, "copy")).FullName;
        return new SessionRequest(
            Folder: copy,
            TempFolder: folder,
            Model: new ModelChoice(Name: "haiku", Level: "low"),
            ExactModel: "haiku",
            Role: Role.Writer,
            Prompt: "Answer only: ok",
            ResumeId: "",
            TurnsLeft: 1,
            TimeLeft: SessionLimit,
            ExtraEnvironment: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["ANTHROPIC_BASE_URL"] = address,
                ["ANTHROPIC_AUTH_TOKEN"] = "none",
                ["CLAUDE_CONFIG_DIR"] = Path.Combine(folder, "home"),
                ["NO_PROXY"] = loopback,
                ["no_proxy"] = loopback,
            },
            SettingsFile: "",
            Skills: SkillSet.None);
    }

    private static string Hash(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}

public sealed partial record LaunchText(string System, string Tools)
{
    private const string SystemName = "system";

    public static LaunchText Read(string request, string folder)
    {
        JsonElement call = JsonElement.Parse(request);
        IEnumerable<JsonElement> systemMessages =
            call.ReadList("messages").Where(message => message.ReadText("role") == SystemName);
        IEnumerable<string> blocks = call
            .ReadList(SystemName)
            .Concat(systemMessages.SelectMany(message => message.ReadList("content")))
            .Select(block => block.ReadText("text"));
        return new LaunchText(
            System: Normalize(string.Join("\n\n", blocks), folder),
            Tools: Normalize(call.Find("tools").GetRawText(), folder));
    }

    private static string Normalize(string text, string folder)
    {
        string withoutPaths = text
            .ReplaceLineEndings("\n")
            .Replace(folder + Path.DirectorySeparatorChar, "<folder>/", StringComparison.Ordinal);
        return PlatformLine().Replace(Date().Replace(withoutPaths, "<date>"), "${name}<platform>");
    }

    [GeneratedRegex(@"\b\d{4}-\d{2}-\d{2}\b", RegexOptions.CultureInvariant)]
    private static partial Regex Date();

    [GeneratedRegex(
        @"^(?<name> - (Platform|Shell|OS Version): ).*$",
        RegexOptions.Multiline | RegexOptions.ExplicitCapture)]
    private static partial Regex PlatformLine();
}

internal sealed class LaunchListener : IAsyncDisposable
{
    private readonly WebApplication _application;

    private string? _firstRequest;

    private LaunchListener(WebApplication application) => _application = application;

    public string Address => _application.Urls.First();

    public string? FirstRequest => Volatile.Read(ref _firstRequest);

    public static async Task<LaunchListener> StartAsync()
    {
        WebApplicationBuilder builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().ConfigureKestrel(options => options.Listen(IPAddress.Loopback, port: 0));
        WebApplication application = builder.Build();
        LaunchListener listener = new LaunchListener(application);
        application.Run(listener.KeepFirstAndRefuseAsync);
        await application.StartAsync();
        return listener;
    }

    public ValueTask DisposeAsync() => _application.DisposeAsync();

    private async Task KeepFirstAndRefuseAsync(HttpContext context)
    {
        using StreamReader reader = new StreamReader(context.Request.Body);
        string body = await reader.ReadToEndAsync();
        if (context.Request.Path == "/v1/messages")
        {
            Interlocked.CompareExchange(ref _firstRequest, body, comparand: null);
        }

        context.Response.StatusCode = StatusCodes.Status400BadRequest; // Claude Code does not ask again after it.
        await context.Response.WriteAsJsonAsync(new
        {
            type = "error",
            error = new { type = "invalid_request_error", message = "Only the request was wanted." },
        });
    }
}
