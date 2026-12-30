namespace ModelBench.Sessions;

internal static class MockModelVariables
{
    // What points Claude Code at a mock model of the runner: no login, no proxy and no settings of the user.
    public static Dictionary<string, string> For(string address, string homeFolder)
    {
        const string loopback = "127.0.0.1";
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ANTHROPIC_BASE_URL"] = address,
            ["ANTHROPIC_AUTH_TOKEN"] = "none",
            ["CLAUDE_CONFIG_DIR"] = homeFolder,
            ["NO_PROXY"] = loopback,
            ["no_proxy"] = loopback,
        };
    }
}
