using System.Diagnostics;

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

    public static ProgramRun BuildInNewFolder(Action<string> addCode, params string[] buildArguments)
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            CopyTo(folder);
            addCode(folder);
            ProcessStartInfo build = new ProcessStartInfo(
                "dotnet",
                ["build", .. buildArguments, "--verbosity", "quiet", "--nologo"])
            {
                WorkingDirectory = folder,
            };
            return ProgramRun.Start(build);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    public static void CopyTo(string folder)
    {
        foreach (string fileName in FileNames)
        {
            File.Copy(Path.Combine(Repository.FindRoot(), fileName), Path.Combine(folder, fileName));
        }
    }
}
