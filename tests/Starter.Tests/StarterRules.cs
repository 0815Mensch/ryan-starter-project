namespace Starter.Tests;

internal static class StarterRules
{
    public static readonly IReadOnlyList<string> FileNames =
    [
        "Directory.Build.props",
        ".editorconfig",
        "Analyzers.globalconfig",
        "CodeMetricsConfig.txt",
        "SonarLint.xml",
        "global.json",
    ];

    public static void CopyTo(string folder)
    {
        foreach (string fileName in FileNames)
        {
            File.Copy(Path.Combine(Repository.FindRoot(), fileName), Path.Combine(folder, fileName));
        }
    }
}
