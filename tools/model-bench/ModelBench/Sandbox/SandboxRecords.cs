using ModelBench.Sessions;

namespace ModelBench.Sandbox;

// A record is a file beside the folder that a sandbox shares: a later call is another process, and no sandbox can
// reach it there.
public static class SandboxRecords
{
    private const string Suffix = ".sandbox-left";

    public static void Add(string folder, string sandbox) => File.WriteAllText(Locate(folder, sandbox), "");

    public static void Delete(string folder, string sandbox) => File.Delete(Locate(folder, sandbox));

    public static IReadOnlyList<string> List(string folder)
    {
        string start = Path.GetFileName(folder) + ".";
        return
        [
            .. new DirectoryInfo(Path.Combine(folder, ".."))
                .EnumerateFiles($"{start}*{Suffix}")
                .Select(record => record.Name[start.Length..^Suffix.Length]),
        ];
    }

    public static async Task RemoveSandboxesAsync(string folder, SandboxProgram program)
    {
        foreach (string sandbox in List(folder))
        {
            if (await program.IsDaemonStoppedAsync())
            {
                throw new SandboxLeftException(Describe(folder, sandbox, SandboxProgram.HowToStartDaemon));
            }

            ProcessOutcome removal = await program.RemoveSandboxAsync(sandbox);
            if (!SandboxProgram.IsRemoved(removal))
            {
                throw new SandboxLeftException(Describe(folder, sandbox, SandboxProgram.Describe(removal)));
            }

            Delete(folder, sandbox);
        }
    }

    public static string Describe(string folder, string sandbox, string whyNotRemoved) =>
        $"The sandbox {sandbox} could not be removed: {whyNotRemoved}\n"
        + $"It can still change {folder}, which the runner left as it is. "
        + $"Remove the sandbox by hand first, with sbx rm {sandbox} --force, if it is still there, then that folder.";

    private static string Locate(string folder, string sandbox) => $"{folder}.{sandbox}{Suffix}";
}
