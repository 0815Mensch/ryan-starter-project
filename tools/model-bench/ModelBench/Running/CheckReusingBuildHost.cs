using System.Security.Cryptography;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class CheckReusingBuildHost(IBuildHost host) : IBuildHost
{
    private static readonly string GitFolder = ".git" + Path.DirectorySeparatorChar;

    private readonly Dictionary<string, BuildRun> _finished = new Dictionary<string, BuildRun>(StringComparer.Ordinal);

    public BuildPlace Place => host.Place;

    public Task<ShellWrapper> PrepareRunAsync(
        Ticket ticket,
        Workspace workspace,
        IReadOnlyDictionary<string, string> gitEnvironment) =>
        host.PrepareRunAsync(ticket, workspace, gitEnvironment);

    public async Task<BuildRun> RunAsync(string folder, ProcessRequest command)
    {
        string key = DescribeBuild(folder, command);
        if (_finished.TryGetValue(key, out BuildRun? earlier))
        {
            return earlier;
        }

        BuildRun run = await host.RunAsync(folder, command);
        if (MachineTrouble.ShowsIn(run))
        {
            _finished.Clear();
        }
        else if (run is Ran { Outcome: Finished })
        {
            _finished.Add(key, run);
        }

        return run;
    }

    private static string DescribeBuild(string folder, ProcessRequest command)
    {
        IEnumerable<string> files = Directory
            .EnumerateFiles(folder, "*", WorkFiles.EveryEntry)
            .Select(file => Path.GetRelativePath(folder, file))
            .Where(file => !file.StartsWith(GitFolder, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .SelectMany(file => new[] { file, HashContent(Path.Combine(folder, file)) });
        return string.Join('\0', [command.FileName, .. command.Arguments, .. files]);
    }

    private static string HashContent(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
}
