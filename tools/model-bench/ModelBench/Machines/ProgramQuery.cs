using ModelBench.Sessions;

namespace ModelBench.Machines;

public static class ProgramQuery
{
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(10);

    public static ReadProgram WithEnvironment(IReadOnlyDictionary<string, string> environment) =>
        async (fileName, arguments) =>
        {
            ProcessRequest request = new ProcessRequest(
                fileName, arguments, environment, Path.GetTempPath(), Input: "", TimeLimit);
            return await ProcessRunner.RunAsync(request) is Finished { ExitCode: 0 } finished ? finished.Output : "";
        };
}
