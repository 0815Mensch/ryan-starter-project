using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sandbox;

namespace ModelBench.Sessions.Wrappers;

public sealed class LocalModels(Uri serverAddress) : IDisposable
{
    private static readonly TimeSpan LoadLimit = TimeSpan.FromMinutes(10);

    private readonly HttpClient _client = new HttpClient(new SocketsHttpHandler { UseProxy = false })
    {
        BaseAddress = serverAddress,
        Timeout = LoadLimit,
    };

    private OllamaServer? _server;

    // One server for the whole benchmark call, so that its version is asked once.
    private OllamaServer Server => _server ??= new OllamaServer(_client);

    public static async Task<LoadedModel> ResolveAsync(
        ModelChoice claude,
        Func<ModelChoice, Task<string>> resolveClaudeAsync) =>
        new LoadedModel(await resolveClaudeAsync(claude), RunInputs.ModelsOwnContext);

    public Task<LoadedModel> LoadAsync(ModelChoice model, Func<ModelChoice, Task<string>> resolveClaudeAsync) =>
        model.IsLocal ? Server.LoadAsync(model.Name) : ResolveAsync(model, resolveClaudeAsync);

    public LocalSessions CreateSessions(RepositoryFiles files, SandboxProgram program)
    {
        TemplateManifest manifest = TemplateManifest.Read(Template.LocateManifest(files));
        return new LocalSessions(new LocalServices(
            ServerAddress: serverAddress,
            Server: Server,
            Sandbox: new DockerSandbox(program, manifest.Name, [.. InstructionFiles.Names]),
            WrapperVersions: manifest.WrapperVersions,
            ProxyPort: SandboxNetwork.ModelProxyPort));
    }

    public void Dispose() => _client.Dispose();
}
