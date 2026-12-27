using System.Diagnostics;

namespace Starter.Tests;

public sealed class ToolFolderTests
{
    private const string PrStatusFolder = "pr-status";

    private const string PrStatusFile = "PrStatus.cs";

    private const string CheckOpenPrsFolder = "check-open-prs";

    private const string CheckOpenPrsFile = "CheckOpenPrs.cs";

    private const string SharedCodeSwitchLine = "#:property UsesSharedTools=true";

    private const string BrokenCodeFixture = "ToolBuild/Broken.cs";

    private const string TargetsFixture = "ToolBuild/Directory.Build.targets";

    private const string ToolFilePlaceholder = "{toolFile}";

    [Fact]
    public void Assert_pr_status_starts_from_its_folder_under_a_root_that_would_break_it()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock gh is a shell script.");
        using ForeignRepository repository = ForeignRepository.CreateFor(PrStatusFolder);
        MockGh gh = new MockGh(Path.Combine(repository.Root, "bin"));
        gh.CreateFolderAndWriteScript();
        gh.Answer("repos/acme/menu/pulls?state=open&per_page=100&page=1", "[]");
        ProcessStartInfo start = repository.PrepareStartInToolFolder(PrStatusFile);
        gh.PutFirstOnPath(start);

        ProgramRun run = ProgramRun.Start(start);

        Assert.True(run.ExitCode == 0, run.Output + run.Errors);
        Assert.Equal("No open pull request in acme/menu.\n", run.Output);
    }

    [Fact]
    public void Assert_check_open_prs_starts_from_its_folder_under_a_root_that_would_break_it()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock gh is a shell script.");
        using ForeignRepository repository = ForeignRepository.CreateFor(CheckOpenPrsFolder);
        string origin = Directory.CreateTempSubdirectory().FullName;
        try
        {
            MockGh gh = new MockGh(Path.Combine(repository.Root, "bin"));
            gh.CreateFolderAndWriteScript();
            gh.Answer("repos/acme/menu/pulls?state=open&per_page=100&page=1", "[]");
            PublishOneCommitToOrigin(repository.Root, Path.Combine(origin, "acme", "menu.git"));
            ProcessStartInfo start = repository.PrepareStartInToolFolder(CheckOpenPrsFile);
            gh.PutFirstOnPath(start);

            ProgramRun run = ProgramRun.Start(start);

            Assert.True(run.ExitCode == 0, run.Output + run.Errors);
            Assert.Matches(@"^Checked 0 of the open pull requests against main [0-9a-f]{7}: all pass\.\n$", run.Output);
        }
        finally
        {
            DeleteFolder(origin);
        }
    }

    [Theory]
    [InlineData(PrStatusFolder, PrStatusFile)]
    [InlineData(CheckOpenPrsFolder, CheckOpenPrsFile)]
    public void Assert_a_tool_keeps_the_build_rules_of_the_starter(string toolFolder, string toolFile)
    {
        ProgramRun build = BuildWithTheStarterRules(toolFolder, toolFile, brokenFile: null);

        Assert.True(build.ExitCode == 0, build.Output);
    }

    [Fact]
    public void Assert_a_broken_rule_in_a_second_file_fails_the_build_of_a_tool()
    {
        ProgramRun build = BuildWithTheStarterRules(PrStatusFolder, PrStatusFile, brokenFile: "Broken.cs");

        Assert.NotEqual(0, build.ExitCode);
        Assert.Contains("IDE0011", build.Output);
    }

    [Theory]
    [InlineData(PrStatusFolder)]
    [InlineData(CheckOpenPrsFolder)]
    public void Assert_every_document_starts_a_helper_from_its_folder(string toolFolder)
    {
        IEnumerable<string> documentsWithAWrongCommand = FindDocumentsThatStartHelpers(toolFolder)
            .Where(document => HoldsAWrongStartCommand(File.ReadAllText(document), toolFolder));

        Assert.Empty(documentsWithAWrongCommand);
    }

    private static bool HoldsAWrongStartCommand(string text, string toolFolder)
    {
        string enterFolder = $"cd tools/{toolFolder} &&";
        return text.Contains($"dotnet run tools/{toolFolder}/", StringComparison.Ordinal)
            || text.Replace($"({enterFolder}", string.Empty, StringComparison.Ordinal)
                .Contains(enterFolder, StringComparison.Ordinal);
    }

    private static IEnumerable<string> FindDocumentsThatStartHelpers(string toolFolder)
    {
        string root = Repository.FindRoot();
        string[] skillFolders = ["skills", ".claude/skills", ".agents/skills"];
        return skillFolders
            .Select(folder => Path.Combine(root, folder))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.md", SearchOption.AllDirectories))
            .Append(Path.Combine(root, ".claude", "agents", "check-runner.md"))
            .Append(Path.Combine(root, "specs", toolFolder, "spec.md"));
    }

    private static ProgramRun BuildWithTheStarterRules(string toolFolder, string toolFile, string? brokenFile)
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            CopyStarterRules(folder);
            CopyToolCode(toolFolder, toolFile, folder);
            if (brokenFile is not null)
            {
                FixtureFiles.CopyTo(BrokenCodeFixture, Path.Combine(folder, brokenFile));
            }

            ProcessStartInfo build = new ProcessStartInfo(
                "dotnet",
                ["build", toolFile, "--verbosity", "quiet", "--nologo"])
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

    private static void CopyStarterRules(string target)
    {
        string[] ruleFiles =
        [
            "Directory.Build.props",
            ".editorconfig",
            "CodeMetricsConfig.txt",
            "SonarLint.xml",
            "global.json",
        ];
        foreach (string ruleFile in ruleFiles)
        {
            File.Copy(Path.Combine(Repository.FindRoot(), ruleFile), Path.Combine(target, ruleFile));
        }
    }

    private static void CopyToolCode(string toolFolder, string toolFile, string target)
    {
        string toolsFolder = Path.Combine(Repository.FindRoot(), "tools");
        string source = Path.Combine(toolsFolder, toolFolder);
        CopyCodeFiles(source, target);
        if (File.ReadAllLines(Path.Combine(source, toolFile)).Contains(SharedCodeSwitchLine, StringComparer.Ordinal))
        {
            CopyCodeFiles(Path.Combine(toolsFolder, "shared"), target);
        }

        File.WriteAllText(
            Path.Combine(target, "Directory.Build.targets"),
            FixtureFiles.ReadText(TargetsFixture).Replace(ToolFilePlaceholder, toolFile));
    }

    private static void PublishOneCommitToOrigin(string folder, string origin)
    {
        File.WriteAllText(Path.Combine(folder, "menu.txt"), "soup\n");
        RunGit(folder, "init", "-q", "--bare", "-b", "main", origin);
        RunGit(folder, "remote", "set-url", "origin", origin);
        RunGit(folder, "checkout", "-q", "-b", "main");
        RunGit(folder, "add", "menu.txt");
        RunGit(folder, "-c", "user.name=test", "-c", "user.email=test@localhost", "commit", "-q", "-m", "soup");
        RunGit(folder, "push", "-q", "origin", "main");
    }

    private static void RunGit(string folder, params string[] arguments)
    {
        ProgramRun run = ProgramRun.Start(new ProcessStartInfo("git", arguments) { WorkingDirectory = folder });
        Assert.True(run.ExitCode == 0, run.Errors);
    }

    private static void DeleteFolder(string folder)
    {
        foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(folder, recursive: true);
    }

    private static void CopyCodeFiles(string source, string target)
    {
        foreach (string file in Directory.GetFiles(source, "*.cs"))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        }
    }
}
