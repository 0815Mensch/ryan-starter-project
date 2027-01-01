using ModelBench.Sessions;

namespace ModelBench.Machines;

public static class ProgramQuery
{
    public static TimeSpan UsualLimit { get; } = TimeSpan.FromSeconds(10);

    public static ReadProgram WithEnvironment(IReadOnlyDictionary<string, string> environment, TimeSpan limit) =>
        async (fileName, arguments) =>
        {
            ProcessRequest request = new ProcessRequest(
                fileName, arguments, environment, Path.GetTempPath(), Input: "", limit);
            return await ProcessRunner.RunAsync(request) is Finished { ExitCode: 0 } finished ? finished.Output : "";
        };
}
