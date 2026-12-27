namespace ModelBench.Grading;

public static class BuildServers
{
    public static void TurnOff(IDictionary<string, string> environment)
    {
        environment["MSBUILDDISABLENODEREUSE"] = "1";
        environment["UseSharedCompilation"] = "false";
    }
}
