namespace ModelBench.Tests;

internal static class GitBash
{
    private static readonly string[] PlacesBesideGit = ["../usr/bin/bash.exe", "../../usr/bin/bash.exe"];

    // Git for Windows brings bash but keeps it off the PATH, and Windows itself finds the bash of WSL first.
    public static string Program => OperatingSystem.IsWindows() ? LocateBesideGit() : "/bin/bash";

    private static string LocateBesideGit() =>
        (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(folder => File.Exists(Path.Combine(folder, "git.exe")))
            .SelectMany(folder => PlacesBesideGit.Select(place => Path.GetFullPath(Path.Combine(folder, place))))
            .FirstOrDefault(File.Exists)
        ?? throw new InvalidOperationException("No bash.exe of Git for Windows is beside a git.exe on the PATH.");
}
