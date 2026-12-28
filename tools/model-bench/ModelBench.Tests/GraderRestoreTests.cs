using ModelBench.Copies;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.GraderFixture;

namespace ModelBench.Tests;

public sealed class GraderRestoreTests(GraderFixture repository) : IClassFixture<GraderFixture>, IDisposable
{
    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-graded");

    private readonly TemporaryFolder _home = TemporaryFolder.Create("test-home");

    public void Dispose()
    {
        _work.Dispose();
        _home.Dispose();
    }

    [Fact]
    public async Task Assert_right_work_that_adds_a_locked_package_passes()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        await AddLockedPackageAsync(model);

        AssertPassed(await repository.GradeAsync(model, MockBuildHost.BuildingAll));
    }

    [Fact]
    public async Task Assert_a_crlf_lock_file_and_a_hostile_git_config_still_pass()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        string lockFile = Path.Combine(model.Root, "tests/Toolshed.Tests/packages.lock.json");
        string locked = await File.ReadAllTextAsync(lockFile, TestContext.Current.CancellationToken);
        TestFile.Write(lockFile, locked.ReplaceLineEndings("\r\n"));
        WriteHostileGitConfig();
        MockBuildHost host = new MockBuildHost(command => MockBuildHost.BuildingCheck.RunAsync(
            command.Folder,
            command with
            {
                Environment = new Dictionary<string, string>(command.Environment)
                {
                    ["HOME"] = _home.Path,
                    ["NUGET_PACKAGES"] = LocatePackages(),
                },
            }));

        AssertPassed(await repository.GradeAsync(model, host));
    }

    private void WriteHostileGitConfig()
    {
        string attributes = Path.Combine(_home.Path, "attributes");
        TestFile.Write(attributes, "packages.lock.json filter=broken\n");
        TestFile.Write(
            Path.Combine(_home.Path, ".gitconfig"),
            $"[core]\n\tattributesFile = {attributes.Replace('\\', '/')}\n"
            + "[filter \"broken\"]\n\tclean = false\n\trequired = true\n");
    }

    private static string LocatePackages() =>
        Environment.GetEnvironmentVariable("NUGET_PACKAGES")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");

    private static async Task AddLockedPackageAsync(Workspace model)
    {
        GraderFixture.Write(
            model,
            MockProject.SourceProjectFile,
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup><PackageReference Include="Microsoft.Bcl.AsyncInterfaces" Version="6.0.0" /></ItemGroup>
            </Project>
            """);
        await MockProject.RestoreAsync(model.Root);
    }
}
