using System.Diagnostics;

namespace Starter.Tests;

internal sealed class ForeignRepository : IDisposable
{
    private const string ToolsFolder = "tools";

    private const string SharedCodeFolder = "shared";

    private static readonly Dictionary<string, string> RootFilesThatBreakATool = new Dictionary<string, string>
    {
        ["global.json"] = """{ "sdk": { "version": "8.0.100", "rollForward": "disable" } }""",
        ["Directory.Build.props"] = """
            <Project>
              <ItemGroup>
                <PackageReference Include="No.Such.Package" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """,
        ["Directory.Build.targets"] = """
            <Project>
              <Target Name="BreakTheTool" BeforeTargets="Build">
                <Error Text="The root reached the tool." />
              </Target>
            </Project>
            """,
        ["Directory.Packages.props"] = """
            <Project>
              <PropertyGroup>
                <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
              </PropertyGroup>
              <ItemGroup>
                <GlobalPackageReference Include="No.Such.Package" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """,
        [".editorconfig"] = """
            root = true

            [*.cs]
            # The code of a tool and of tools/shared breaks this rule, so either fails if the root reaches it.
            dotnet_code_quality.api_surface = all
            dotnet_diagnostic.CA1002.severity = error

            """,
    };

    private readonly string _toolFolder;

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

    public void Dispose()
    {
        foreach (string file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(Root, recursive: true);
    }

    private void RunGit(params string[] arguments)
    {
        ProgramRun run = ProgramRun.Start(new ProcessStartInfo("git", arguments) { WorkingDirectory = Root });
        Assert.True(run.ExitCode == 0, run.Errors);
    }

    private void WriteRootFiles()
    {
        foreach ((string name, string content) in RootFilesThatBreakATool)
        {
            File.WriteAllText(Path.Combine(Root, name), content);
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
