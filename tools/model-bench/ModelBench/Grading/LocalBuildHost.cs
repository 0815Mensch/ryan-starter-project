using System.Collections;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Grading;

public sealed class LocalBuildHost : IBuildHost
{
    // MSBuild takes every variable for a property, and a build runs code a model wrote: only these reach it.
    private static readonly HashSet<string> KeptVariables = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "PATH", "PATHEXT", "COMSPEC", "SystemRoot", "SystemDrive", "windir", "OS",
        "HOME", "HOMEDRIVE", "HOMEPATH", "USERPROFILE", "APPDATA", "LOCALAPPDATA",
        "TMPDIR", "TEMP", "TMP",
        "ProgramData", "ProgramFiles", "ProgramFiles(x86)", "PROCESSOR_ARCHITECTURE", "NUMBER_OF_PROCESSORS",
        "DOTNET_ROOT", "NUGET_PACKAGES",
        "HTTP_PROXY", "HTTPS_PROXY", "NO_PROXY", "SSL_CERT_FILE", "SSL_CERT_DIR",
    };

    private static readonly string[] ShellFoldersBesideGit = ["../bin", "../usr/bin", "../../bin"];

    public BuildPlace Place => BuildPlace.Local;

    public async Task<BuildRun> RunAsync(string folder, ProcessRequest command)
    {
        Dictionary<string, string> environment = ReadKeptVariables();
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

    private static Dictionary<string, string> ReadKeptVariables() =>
        Environment
            .GetEnvironmentVariables()
            .Cast<DictionaryEntry>()
            .Where(variable => KeptVariables.Contains($"{variable.Key}"))
            .ToDictionary(
                variable => $"{variable.Key}",
                variable => $"{variable.Value}",
                OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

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
