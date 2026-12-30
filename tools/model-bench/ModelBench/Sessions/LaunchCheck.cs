using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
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

    private const string BashName = "Bash";

    private const string BlankLine = "\n\n";

    private const string GitBashSyntaxParagraph =
        "This tool runs Git Bash (POSIX sh), not cmd.exe or PowerShell. "
        + "Use Unix shell syntax: `/dev/null` not `NUL`, forward slashes, `$VAR` not `%VAR%` or `$env:VAR`.";

    private const string GitBashPathParagraph =
        "Git Bash converts `/tmp/...` and `/c/...` paths for Windows programs such as python and node "
        + "only in arguments and environment variables, not inside a script, a heredoc or inline code, "
        + "even where `$HOME` or `$(pwd)` put them there. "
        + "Inside code, use a relative path or a drive path such as `C:/...`, or pass the path as an argument. "
        + "`/tmp` is usually not `C:/tmp`. "
        + "Do not give `/tmp/...` paths to Read or Write, which look for them on the current drive.";

    private static readonly string[] WindowsBashParagraphs = [GitBashSyntaxParagraph, GitBashPathParagraph];

    private static readonly JsonSerializerOptions ToolsOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = true,
    };

    public static LaunchText Read(string request, string folder)
    {
        JsonElement call = JsonElement.Parse(request);
        return new LaunchText(
            System: Normalize(BillingVersion().Replace(SystemText(call), "${name}<version>;"), folder),
            Tools: Normalize(ToolsText(call), folder));
    }

    private static string SystemText(JsonElement call)
    {
        IEnumerable<JsonElement> systemMessages =
            call.ReadList("messages").Where(message => message.ReadText("role") == SystemName);
        IEnumerable<string> blocks = call
            .ReadList(SystemName)
            .Concat(systemMessages.SelectMany(message => message.ReadList("content")))
            .Select(block => block.ReadText("text"));
        return string.Join(BlankLine, blocks);
    }

    private static string ToolsText(JsonElement call)
    {
        JsonArray tools = JsonNode.Parse(call.Find("tools").GetRawText()) as JsonArray
            ?? throw new InvalidOperationException("Claude Code's request has no list of tools.");
        foreach (JsonObject bash in tools.OfType<JsonObject>().Where(IsBash))
        {
            string description = bash["description"]?.GetValue<string>()
                ?? throw new InvalidOperationException("Claude Code's Bash tool has no description.");
            bash["description"] = WithoutWindowsNote(description);
        }

        return tools.ToJsonString(ToolsOptions);
    }

    private static bool IsBash(JsonObject tool) => tool["name"]?.GetValue<string>() == BashName;

    private static string WithoutWindowsNote(string description) =>
        WindowsBashParagraphs.Aggregate(
            description,
            (text, paragraph) => text.Replace(paragraph + BlankLine, "", StringComparison.Ordinal));

    private static string Normalize(string text, string folder)
    {
        string withoutPaths = text
            .ReplaceLineEndings("\n")
            .Replace(folder + Path.DirectorySeparatorChar, "<folder>/", StringComparison.Ordinal);
        return PlatformLine().Replace(Date().Replace(withoutPaths, "<date>"), "${name}<platform>");
    }

    [GeneratedRegex(@"^(?<name>x-anthropic-billing-header: cc_version=)[^;\n]*;", RegexOptions.Multiline)]
    private static partial Regex BillingVersion();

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
