using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Grading;

public sealed class LocalBuildHost(IReadOnlyDictionary<string, string> userEnvironment) : IBuildHost
{
    private static readonly string[] ShellFoldersBesideGit = ["../bin", "../usr/bin", "../../bin"];

    private static readonly StringComparer VariableNames =
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    public BuildPlace Place => BuildPlace.Local;

    public Task<ShellWrapper> PrepareRunAsync(
        Ticket ticket,
        Workspace workspace,
        IReadOnlyDictionary<string, string> gitEnvironment) =>
        Task.FromResult(ShellWrapper.None);

    public async Task<BuildRun> RunAsync(string folder, ProcessRequest command)
    {
        // MSBuild takes every variable for a property, and a build runs code a model wrote: only these reach it.
        Dictionary<string, string> environment =
            new Dictionary<string, string>(PassedVariables.Select(userEnvironment), VariableNames);
        string searchPath = environment.GetValueOrDefault("PATH", "");
        foreach (KeyValuePair<string, string> variable in command.Environment)
        {
            environment[variable.Key] = variable.Value;
        }

        ProcessRequest local = command with
        {
            FileName = LocateProgram(command.FileName, searchPath),
            Environment = environment,
            Folder = folder,
        };
        return new Ran(await ProcessRunner.RunAsync(local));
    }

    // Git for Windows brings sh, but does not put it on the PATH.
    private static string LocateProgram(string name, string searchPath)
    {
        IEnumerable<string> candidates = searchPath
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(folder => File.Exists(Path.Combine(folder, "git.exe")))
            .SelectMany(folder => ShellFoldersBesideGit.Select(
                shellFolder => Path.GetFullPath(Path.Combine(folder, shellFolder, name + ".exe"))));
        return candidates.FirstOrDefault(File.Exists, name);
    }
}
