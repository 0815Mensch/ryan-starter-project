using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;

namespace ModelBench.Tests.Mocks;

internal static class MockStream
{
    public static bool IsAskedFor(ReceivedRequest request) =>
        request.Json.TryGetProperty("stream", out System.Text.Json.JsonElement stream) && stream.GetBoolean();

    public static async Task WriteAsync(HttpContext context, JsonObject data)
    {
        await context.Response.WriteAsync($"event: {data["type"]}\ndata: {data.ToJsonString()}\n\n");
        await context.Response.Body.FlushAsync();
    }

    public static async Task CutOffAsync(HttpContext context)
    {
        await context.Response.Body.FlushAsync();

        // Gives the start of the answer time to arrive, so that the cut is seen as one inside the answer.
        await Task.Delay(TimeSpan.FromMilliseconds(200));
        context.Abort();
    }

    public static async Task WaitForTheReaderToLeaveAsync(HttpContext context) =>
        await Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted)
            .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

    public static Task WriteErrorAsync(HttpContext context, ErrorAnswer error, JsonObject body)
    {
        context.Response.StatusCode = (int)error.Status;
        context.Response.ContentType = "application/json";
        return context.Response.WriteAsync(body.ToJsonString());
    }

    public static Task WriteWholeAsync(HttpContext context, JsonObject body)
    {
        context.Response.ContentType = "application/json";
        return context.Response.WriteAsync(body.ToJsonString());
    }
}
