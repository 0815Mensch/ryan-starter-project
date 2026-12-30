using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ModelBench.Sessions;

namespace ModelBench.Local;

public sealed class OllamaServer(HttpClient client)
{
    private const int UsualPort = 11434;

    private const string AnyRun = "a run";

    private readonly object _versionLock = new object();

    private Task<string>? _version;

    public static readonly Uri UsualAddress =
        new UriBuilder(Uri.UriSchemeHttp, IPAddress.Loopback.ToString(), UsualPort).Uri;

    // Loads the model, so that the server can say with which context size it runs.
    public async Task<LoadedModel> LoadAsync(string model)
    {
        using JsonContent load = JsonContent.Create(new { model, stream = false });
        await AskAsync(model, () => client.PostAsync(new Uri("api/generate", UriKind.Relative), load));
        string running = await AskAsync(model, () => client.GetAsync(new Uri("api/ps", UriKind.Relative)));
        JsonElement loaded = FindRunning(JsonElement.Parse(running), model);
        long contextSize = loaded.ReadInteger("context_length");
        return contextSize > 0
            ? new LoadedModel($"{model}@{loaded.ReadText("digest")}", checked((int)contextSize))
            : throw Refuse(model, "it names no context size for the loaded model");
    }

    // Asked once per server. A failed ask is forgotten, so that the next call asks again.
    public async Task<string> VersionAsync()
    {
        Task<string> asked = StartVersionAsk();
        try
        {
            return await asked;
        }
        catch (Exception)
        {
            ForgetVersion(asked);
            throw;
        }
    }

    private Task<string> StartVersionAsk()
    {
        lock (_versionLock)
        {
            _version ??= AskVersionAsync();
            return _version;
        }
    }

    private void ForgetVersion(Task<string> failed)
    {
        lock (_versionLock)
        {
            if (ReferenceEquals(_version, failed))
            {
                _version = null;
            }
        }
    }

    private async Task<string> AskVersionAsync()
    {
        string answer = await AskAsync(AnyRun, () => client.GetAsync(new Uri("api/version", UriKind.Relative)));
        string version = JsonElement.Parse(answer).ReadText("version");
        return version.Length > 0 ? version : throw Refuse(AnyRun, "it names no version");
    }

    private async Task<string> AskAsync(string model, Func<Task<HttpResponseMessage>> send)
    {
        try
        {
            using HttpResponseMessage answer = await send();
            string body = await answer.Content.ReadAsStringAsync();
            return answer.IsSuccessStatusCode ? body : throw Refuse(model, body);
        }
        catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
        {
            throw Refuse(model, error.Message);
        }
    }

    private JsonElement FindRunning(JsonElement running, string model)
    {
        string name = model.Contains(':', StringComparison.Ordinal) ? model : $"{model}:latest";
        JsonElement found = running.ReadList("models").FirstOrDefault(entry => entry.ReadText("name") == name);
        return found.ValueKind == JsonValueKind.Object ? found : throw Refuse(model, "it does not list it as loaded");
    }

    private InvalidOperationException Refuse(string model, string reason) =>
        new InvalidOperationException(
            $"The model server at {client.BaseAddress} cannot be used for {model}: {reason}");
}

public sealed record LoadedModel(string ExactId, int ContextSize);
