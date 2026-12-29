namespace ModelBench.Grading;

internal static class DotNetSwitches
{
    public static readonly IReadOnlyDictionary<string, string> All = Create();

    private static Dictionary<string, string> Create()
    {
        Dictionary<string, string> switches = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
            ["TESTINGPLATFORM_TELEMETRY_OPTOUT"] = "1",
            ["DOTNET_NOLOGO"] = "1",
        };
        BuildServers.TurnOff(switches);
        return switches;
    }
}
