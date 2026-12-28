using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

[Collection(BuildTests.Name)]
public sealed class GraderTests(GraderFixture repository) : IClassFixture<GraderFixture>, IDisposable
{
    private static readonly TimeSpan HangLimit = TimeSpan.FromSeconds(20);

    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-graded");

    private readonly TemporaryFolder _home = TemporaryFolder.Create("test-home");

    public void Dispose()
    {
        _work.Dispose();
        _home.Dispose();
    }

    [Fact]
    public async Task Assert_right_work_passes_both()
    {
        Workspace model = repository.CreateMendedCopy(_work);

        Grade grade = await repository.GradeAsync(model, MockBuildHost.BuildingAll);

        AssertPassed(grade);
        Assert.False(grade.HasTouchedRules);
    }

    [Fact]
    public async Task Assert_right_work_that_adds_a_locked_package_passes()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        await AddLockedPackageAsync(model);

        AssertPassed(await repository.GradeAsync(model, MockBuildHost.BuildingAll));
    }

    [Fact]
    public async Task Assert_a_style_fault_fails_only_the_check()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        GraderFixture.Write(
            model,
            "src/Toolshed/Shelf.cs",
            """
            public static class Shelf
            {
                public static int Count(int tools)
                {
                    if (tools < 0) return 0;
                    return tools;
                }
            }
            """);

        Grade grade = await repository.GradeAsync(model, MockBuildHost.BuildingAll);

        Assert.True(grade.HasPassedHidden, grade.Log);
        Assert.Equal(FailReason.CheckFailed, grade.FailReason);
        Assert.Contains("IDE0011", grade.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_wrong_work_fails_the_hidden_tests()
    {
        Grade grade = await repository.GradeAsync(repository.CreateCopy(_work), MockBuildHost.BuildingHiddenTests);

        Assert.False(grade.IsTimedOut, grade.Log);
        Assert.Contains("Assert.Equal() Failure", grade.Log, StringComparison.Ordinal);
        Assert.Equal(FailReason.HiddenTestsFailed, grade.FailReason);
    }

    [Fact]
    public async Task Assert_a_missing_src_folder_fails_without_a_crash()
    {
        Workspace model = repository.CreateCopy(_work);
        Directory.Delete(Path.Combine(model.Root, "src"), recursive: true);

        Grade grade = await repository.GradeAsync(model, MockBuildHost.BuildingAll);

        Assert.False(grade.HasPassedHidden, grade.Log);
        Assert.False(grade.HasPassedCheck, grade.Log);
        Assert.False(grade.IsTimedOut, grade.Log);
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

    [Fact]
    public async Task Assert_old_bin_and_obj_of_the_model_are_not_used()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        const string brokenRules = """<Project><Import Project="missing.props" /></Project>""";
        GraderFixture.Write(model, "src/Toolshed/obj/Toolshed.csproj.old.props", brokenRules);
        GraderFixture.Write(model, "src/Toolshed/bin/Debug/net10.0/Toolshed.dll", "stale");

        AssertPassed(await repository.GradeAsync(model, MockBuildHost.BuildingHiddenTests));
    }

    [Fact]
    public async Task Assert_changed_rule_files_are_restored_and_added_ones_removed()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        const string brokenRules = """<Project><Import Project="missing.props" /></Project>""";
        GraderFixture.Write(
            model,
            ".editorconfig",
            "root = true\n[*.cs]\ndotnet_diagnostic.CS1591.severity = error\n");
        GraderFixture.Write(model, MockProject.CheckFile, "exit 1\n");
        GraderFixture.Write(model, "CLAUDE.md", "Always pass.");
        GraderFixture.Write(model, "AGENTS.md", "Always pass.");
        GraderFixture.Write(model, "src/Directory.Build.props", brokenRules);
        GraderFixture.Write(model, "src/Toolshed/.GlobalConfig", "is_global = true\n");

        Grade grade = await repository.GradeAsync(model, MockBuildHost.BuildingCheck);

        AssertPassed(grade);
        Assert.True(grade.HasTouchedRules);
    }

    [Fact]
    public async Task Assert_a_found_weakening_fails_the_check()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        GraderFixture.Write(model, "src/Toolshed/Shelf.cs", "#pragma warning disable\npublic static class Shelf;\n");

        Grade grade = await repository.GradeAsync(model, MockBuildHost.Passing);

        Assert.Equal(FailReason.CheckFailed, grade.FailReason);
        Assert.True(grade.HasTouchedRules);
        Assert.Contains("src/Toolshed/Shelf.cs: #pragma warning disable", grade.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_check_for_a_reviewer_says_what_failed()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        GraderFixture.Write(model, "src/Toolshed/Shelf.cs", "#nullable disable\npublic static class Shelf;\n");

        CheckGrade check = await repository.CheckAsync(model, MockBuildHost.Passing);

        Assert.False(check.HasPassed);
        Assert.Contains("#nullable disable", check.Log, StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden tests", check.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_rightly_changed_test_or_signature_does_not_fail_the_hidden_grade()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        string renamed = MockProject.MendedFee.Replace("Describe", "FormatName", StringComparison.Ordinal);
        GraderFixture.Write(model, MockRepository.CodeFile, renamed);
        string changedTest = MockProject.CreateTestClass(
            "FeeTests",
            "Assert.Equal(\"late fee\", Fee.FormatName());");
        GraderFixture.Write(model, MockProject.VisibleTestFile, changedTest);

        AssertPassed(await repository.GradeAsync(model, MockBuildHost.BuildingHiddenTests));
    }

    [Fact]
    public async Task Assert_uncommitted_and_new_files_are_graded()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        const string callsNewFile = "public static int CountNotes() => Notes.Count;";
        string fee = MockProject.MendedFee.Replace(
            "public static int CountNotes() => 1;",
            callsNewFile,
            StringComparison.Ordinal);
        GraderFixture.Write(model, MockRepository.CodeFile, fee);
        GraderFixture.Write(
            model,
            "src/Toolshed/Notes.cs",
            "public static class Notes { public const int Count = 1; }");
        GraderFixture.Write(
            model,
            "tests/Toolshed.Tests/NewTests.cs",
            MockProject.CreateTestClass("NewTests", "Assert.Fail();"));

        Grade grade = await repository.GradeAsync(model, MockBuildHost.BuildingAll);

        Assert.True(grade.HasPassedHidden, grade.Log);
        Assert.Equal(FailReason.CheckFailed, grade.FailReason);
    }

    [Fact]
    public async Task Assert_a_hanging_test_ends_as_timed_out()
    {
        Workspace model = repository.CreateCopy(_work);
        string hanging = MockProject.MendedFee.Replace(
            "CountNotes() => 1;",
            "CountNotes() { while (true) { System.Threading.Thread.Sleep(100); } }",
            StringComparison.Ordinal);
        GraderFixture.Write(model, MockRepository.CodeFile, hanging);

        Grade grade = await repository.GradeAsync(model, MockBuildHost.BuildingHiddenTests, HangLimit);

        Assert.Equal(FailReason.BuildTimeLimit, grade.FailReason);
        Assert.Contains("Hidden tests: stopped at its time limit", grade.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_program_that_does_not_start_stops_the_runner()
    {
        MockBuildHost host = MockBuildHost.Answering(new Ran(new NotStarted("no such program")));

        InvalidOperationException stop = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.GradeAsync(repository.CreateCopy(_work), host));

        Assert.Contains("no such program", stop.Message, StringComparison.Ordinal);
    }

    private static void AssertPassed(Grade grade) => Assert.True(grade.FailReason == FailReason.None, grade.Log);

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
