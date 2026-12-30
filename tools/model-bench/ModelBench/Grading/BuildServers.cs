namespace ModelBench.Grading;

public static class BuildServers
{
    private const string SharedCompilerVariable = "UseSharedCompilation";

    public static void TurnOff(IDictionary<string, string> environment)
    {
        environment["MSBUILDDISABLENODEREUSE"] = "1";
        environment[SharedCompilerVariable] = "false";
    }

    public static void ShareCompiler(IDictionary<string, string> environment) =>
        environment[SharedCompilerVariable] = "true";
}
