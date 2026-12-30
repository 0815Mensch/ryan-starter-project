using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using ModelBench.Sessions;

namespace ModelBench.Running;

// The model of the start check: it asks for one shell command and then ends its turn.
public sealed class OneCallMockModel : IAsyncDisposable
{
    public const string CallId = "toolu_start_check";

    public const string Command = "dotnet restore";

    private const string Tool = "Bash";

    private readonly WebApplication _application;

    private OneCallMockModel(WebApplication application) => _application = application;

    public string Address => _application.Urls.First();

    public static async Task<OneCallMockModel> StartAsync()
    {
        WebApplicationBuilder builder = WebApplication.CreateEmptyBuilder(new WebApplicationOptions());
        builder.WebHost.UseKestrelCore().ConfigureKestrel(options => options.Listen(IPAddress.Loopback, port: 0));
        WebApplication application = builder.Build();
        application.Run(AnswerAsync);
        await application.StartAsync();
        return new OneCallMockModel(application);
    }

    public ValueTask DisposeAsync() => _application.DisposeAsync();

    private static Task AnswerAsync(HttpContext context) => context.Request.Path.Value switch
    {
        "/v1/messages" => AnswerMessageAsync(context),
        "/v1/messages/count_tokens" => context.Response.WriteAsJsonAsync(new { input_tokens = 1 }),
        _ => RefuseAsync(context),
    };

    private static Task RefuseAsync(HttpContext context)
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return Task.CompletedTask;
    }

    private static async Task AnswerMessageAsync(HttpContext context)
    {
        JsonElement request = await JsonSerializer.DeserializeAsync<JsonElement>(context.Request.Body);
        bool hasTool = request.ReadList("tools").Any(tool => tool.ReadText("name") == Tool);
        MockReply reply = hasTool && !HoldsResult(request) ? MockReply.Call(CallId, Tool, Command) : MockReply.End;
        string model = request.ReadText("model");
        bool isStreamed = request.Find("stream").ValueKind == JsonValueKind.True;
        await (isStreamed ? reply.StreamAsync(context.Response, model) : reply.WriteAsync(context.Response, model));
    }

    private static bool HoldsResult(JsonElement request) => request
        .ReadList("messages")
        .SelectMany(message => message.ReadList("content"))
        .Any(block => block.ReadText("tool_use_id") == CallId);
}
