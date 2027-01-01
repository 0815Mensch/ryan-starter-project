using System.Text.Json;
using ModelBench.Sessions;

namespace ModelBench.Machines;

public sealed class OllamaCatalog(Uri server, HttpMessageHandler? handler = null) : IModelCatalog
{
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(10);

    public HttpMessageHandler Handler { get; } = handler ?? new SocketsHttpHandler { UseProxy = false };

    public async Task<IReadOnlyList<LocalModelFacts>> ReadAsync(IReadOnlyList<string> names)
    {
        IReadOnlyList<LocalModelFacts> listed = await ReadListedAsync();
        return [.. names.Select(name => Find(listed, name))];
    }

    private async Task<IReadOnlyList<LocalModelFacts>> ReadListedAsync()
    {
        using HttpClient client = new HttpClient(Handler, disposeHandler: false)
        {
            BaseAddress = server,
            Timeout = TimeLimit,
        };
        try
        {
            string answer = await client.GetStringAsync(new Uri("api/tags", UriKind.Relative));
            return [.. JsonElement.Parse(answer).ReadList("models").Select(Read)];
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException or JsonException)
        {
            return [];
        }
    }

    private static LocalModelFacts Read(JsonElement model)
    {
        string quantization = model.TryGetProperty("details", out JsonElement details)
            ? details.ReadText("quantization_level")
            : "";
        return new LocalModelFacts(
            model.ReadText("name"),
            MachineFacts.OrUnknown(model.ReadText("digest")),
            MachineFacts.OrUnknown(quantization));
    }

    private static LocalModelFacts Find(IReadOnlyList<LocalModelFacts> listed, string name)
    {
        string tagged = name.Contains(':', StringComparison.Ordinal) ? name : $"{name}:latest";
        LocalModelFacts found = listed.FirstOrDefault(model => model.Name == tagged) ?? LocalModelFacts.UnknownOf(name);
        return found with { Name = name };
    }
}
