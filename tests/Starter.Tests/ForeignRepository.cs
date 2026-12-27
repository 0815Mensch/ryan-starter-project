using System.Diagnostics;

namespace Starter.Tests;

internal sealed class ForeignRepository : IDisposable
{
    private const string ToolsFolder = "tools";

    private const string SharedCodeFolder = "shared";

    private const string RootFixtures = "ForeignRoot";

    private static readonly string[] RootFilesThatBreakATool =
    [
        "global.json",
        "Directory.Build.props",
        "Directory.Build.targets",
        "Directory.Packages.props",
        ".editorconfig",
    ];

    private readonly string _toolFolder;

    private string? _origin;

    private ForeignRepository(string root, string toolFolder)
    {
        Root = root;
        _toolFolder = toolFolder;
    }

    public string Root { get; }

    public static ForeignRepository CreateFor(string toolFolder)
    {
        ForeignRepository repository = new ForeignRepository(
            Directory.CreateTempSubdirectory().FullName,
            toolFolder);
        repository.RunGit("init", "-q");
        repository.RunGit("remote", "add", "origin", "git@github.com:acme/menu.git");
        repository.WriteRootFiles();
        repository.CopyFromStarter(toolFolder);
        repository.CopyFromStarter(SharedCodeFolder);
        return repository;
    }

    public ProcessStartInfo PrepareStartInToolFolder(string toolFile, params string[] arguments) =>
        new ProcessStartInfo("dotnet", ["run", toolFile, "--", .. arguments])
        {
            WorkingDirectory = Path.Combine(Root, ToolsFolder, _toolFolder),
        };

    public void PublishOneCommitToLocalOrigin()
    {
        _origin = Directory.CreateTempSubdirectory().FullName;
        string bare = Path.Combine(_origin, "acme", "menu.git");
        File.WriteAllText(Path.Combine(Root, "menu.txt"), "soup\n");
        RunGit("init", "-q", "--bare", "-b", "main", bare);
        RunGit("remote", "set-url", "origin", bare);
        RunGit("checkout", "-q", "-b", "main");
        RunGit("add", "menu.txt");
        RunGit("-c", "user.name=test", "-c", "user.email=test@localhost", "commit", "-q", "-m", "soup");
        RunGit("push", "-q", "origin", "main");
    }

    public void Dispose()
    {
        DeleteFolder(Root);
        if (_origin is not null)
        {
            DeleteFolder(_origin);
        }
    }

    private static void DeleteFolder(string folder)
    {
        foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(folder, recursive: true);
    }

    private void RunGit(params string[] arguments)
    {
        ProgramRun run = ProgramRun.Start(new ProcessStartInfo("git", arguments) { WorkingDirectory = Root });
        Assert.True(run.ExitCode == 0, run.Errors);
    }

    private void WriteRootFiles()
    {
        foreach (string name in RootFilesThatBreakATool)
        {
            FixtureFiles.CopyTo($"{RootFixtures}/{name}", Path.Combine(Root, name));
        }
    }

    private void CopyFromStarter(string folderUnderTools)
    {
        string source = Path.Combine(Repository.FindRoot(), ToolsFolder, folderUnderTools);
        string target = Path.Combine(Root, ToolsFolder, folderUnderTools);
        Directory.CreateDirectory(target);
        foreach (string file in Directory.GetFiles(source))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        }
    }
}
