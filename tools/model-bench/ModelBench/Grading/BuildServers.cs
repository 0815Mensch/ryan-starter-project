namespace ModelBench.Grading;

public static class BuildServers
{
    // A build server would outlive the build, keep files of its folder open and serve other builds.
    public static void TurnOff(IDictionary<string, string> environment)
    {
        environment["MSBUILDDISABLENODEREUSE"] = "1";
        environment["UseSharedCompilation"] = "false";
    }
}
