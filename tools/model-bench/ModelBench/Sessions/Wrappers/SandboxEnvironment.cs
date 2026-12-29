using ModelBench.Grading;
using ModelBench.Sandbox;

namespace ModelBench.Sessions.Wrappers;

internal static class SandboxEnvironment
{
    // The proxy asks for no key, but every wrapper wants one.
    public const string ApiKey = "ollama";

    private const string HostFromSandbox = "host.docker.internal";

    public static string ProxyAddress =>
        new UriBuilder(Uri.UriSchemeHttp, HostFromSandbox, SandboxNetwork.ModelProxyPort)
            .Uri.GetLeftPart(UriPartial.Authority);

    public static string ProxyAddressV1 => $"{ProxyAddress}/v1";

    public static Dictionary<string, string> Create(
        SessionRequest request,
        IReadOnlyDictionary<string, string> ofWrapper)
    {
        Dictionary<string, string> environment = new Dictionary<string, string>(DotNetSwitches.All);
        foreach (string name in ClaudeCommand.TemporaryFolderVariables)
        {
            environment[name] = DockerSandbox.LocateInside(request.TempFolder);
        }

        foreach (KeyValuePair<string, string> variable in request.ExtraEnvironment)
        {
            environment[variable.Key] = DockerSandbox.LocateInside(variable.Value);
        }

        foreach (KeyValuePair<string, string> variable in ofWrapper)
        {
            environment[variable.Key] = variable.Value;
        }

        return environment;
    }
}
