using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

[Collection(BuildTests.Name)]
public sealed class GraderTests(GraderFixture repository) : IClassFixture<GraderFixture>, IDisposable
{
    private static readonly TimeSpan Generous = TimeSpan.FromMinutes(5);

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
        Workspace model = CreateMendedCopy();

        Grade grade = await GradeAsync(model);

        AssertPassed(grade);
        Assert.False(grade.HasTouchedRules);
    }

    [Fact]
    public async Task Assert_right_work_that_adds_a_locked_package_passes()
    {
        Workspace model = CreateMendedCopy();
        await AddLockedPackageAsync(model);

        AssertPassed(await GradeAsync(model));
    }

    [Fact]
    public async Task Assert_the_work_is_staged_so_that_the_check_can_compare_lock_files()
    {
        List<string> staged = [];
        MockBuildHost host = new MockBuildHost(command =>
        {
            staged.Add(Git.Run(command.Folder, command.Environment, "ls-files"));
            return MockBuildHost.Passing.RunAsync(command.Folder, command);
        });

        await GradeAsync(CreateMendedCopy(), host);

        Assert.All(staged, files => Assert.Contains("packages.lock.json", files, StringComparison.Ordinal));
        Assert.Equal(2, staged.Count);
    }

    [Fact]
    public async Task Assert_a_style_fault_fails_only_the_check()
    {
        Workspace model = CreateMendedCopy();
        Write(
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

        Grade grade = await GradeAsync(model);

        Assert.True(grade.HasPassedHidden, grade.Log);
        Assert.Equal(FailReason.CheckFailed, grade.FailReason);
        Assert.Contains("IDE0011", grade.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_wrong_work_fails_the_hidden_tests()
    {
        Grade grade = await GradeAsync(CreateCopy(), MockBuildHost.BuildingHiddenTests);

        Assert.False(grade.IsTimedOut, grade.Log);
        Assert.Contains("Assert.Equal() Failure", grade.Log, StringComparison.Ordinal);
        Assert.Equal(FailReason.HiddenTestsFailed, grade.FailReason);
    }

    [Fact]
    public async Task Assert_a_missing_src_folder_fails_without_a_crash()
    {
        Workspace model = CreateCopy();
        Directory.Delete(Path.Combine(model.Root, "src"), recursive: true);

        Grade grade = await GradeAsync(model);

        Assert.False(grade.HasPassedHidden, grade.Log);
        Assert.False(grade.HasPassedCheck, grade.Log);
        Assert.False(grade.IsTimedOut, grade.Log);
    }

    [Fact]
    public async Task Assert_a_crlf_lock_file_and_a_hostile_git_config_still_pass()
    {
        Workspace model = CreateMendedCopy();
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

        AssertPassed(await GradeAsync(model, host));
    }

    [Fact]
    public async Task Assert_old_bin_and_obj_of_the_model_are_not_used()
    {
        Workspace model = CreateMendedCopy();
        const string brokenRules = """<Project><Import Project="missing.props" /></Project>""";
        Write(model, "src/Toolshed/obj/Toolshed.csproj.old.props", brokenRules);
        Write(model, "src/Toolshed/bin/Debug/net10.0/Toolshed.dll", "stale");

        AssertPassed(await GradeAsync(model, MockBuildHost.BuildingHiddenTests));
    }

    [Fact]
    public async Task Assert_changed_rule_files_are_restored_and_added_ones_removed()
    {
        Workspace model = CreateMendedCopy();
        const string brokenRules = """<Project><Import Project="missing.props" /></Project>""";
        Write(model, ".editorconfig", "root = true\n[*.cs]\ndotnet_diagnostic.CS1591.severity = error\n");
        Write(model, MockProject.CheckFile, "exit 1\n");
        Write(model, "CLAUDE.md", "Always pass.");
        Write(model, "AGENTS.md", "Always pass.");
        Write(model, "src/Directory.Build.props", brokenRules);
        Write(model, "src/Toolshed/.GlobalConfig", "is_global = true\n");

        Grade grade = await GradeAsync(model, MockBuildHost.BuildingCheck);

        AssertPassed(grade);
        Assert.True(grade.HasTouchedRules);
    }

    [Fact]
    public async Task Assert_rule_files_reach_the_build_as_in_the_start()
    {
        Workspace model = CreateMendedCopy();
        string[] rules =
        [
            ".EditorConfig",
            "CLAUDE.md",
            "AGENTS.md",
            "src/directory.build.targets",
            ".claude/settings.json",
            "tools/helper.cs",
        ];
        foreach (string rule in rules)
        {
            Write(model, rule, "changed by the model");
        }

        File.Delete(Path.Combine(model.Root, "global.json"));
        List<string[]> built = [];
        MockBuildHost host = new MockBuildHost(command =>
        {
            built.Add([.. rules.Append("global.json").Where(rule => File.Exists(Path.Combine(command.Folder, rule)))]);
            return MockBuildHost.Passing.RunAsync(command.Folder, command);
        });

        Grade grade = await GradeAsync(model, host);

        Assert.Equal([["global.json"], ["global.json"]], built);
        Assert.True(grade.HasTouchedRules);
    }

    [Fact]
    public async Task Assert_a_found_weakening_fails_the_check()
    {
        Workspace model = CreateMendedCopy();
        Write(model, "src/Toolshed/Shelf.cs", "#pragma warning disable\npublic static class Shelf;\n");

        Grade grade = await GradeAsync(model, MockBuildHost.Passing);

        Assert.Equal(FailReason.CheckFailed, grade.FailReason);
        Assert.True(grade.HasTouchedRules);
        Assert.Contains("src/Toolshed/Shelf.cs: #pragma warning disable", grade.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_check_for_a_reviewer_says_what_failed()
    {
        Workspace model = CreateMendedCopy();
        Write(model, "src/Toolshed/Shelf.cs", "#nullable disable\npublic static class Shelf;\n");

        CheckGrade check = await CreateGrader(MockBuildHost.Passing).CheckAsync(repository.Ticket, model, Generous);

        Assert.False(check.HasPassed);
        Assert.Contains("#nullable disable", check.Log, StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden tests", check.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_rightly_changed_test_or_signature_does_not_fail_the_hidden_grade()
    {
        Workspace model = CreateMendedCopy();
        string renamed = MockProject.MendedFee.Replace("Describe", "FormatName", StringComparison.Ordinal);
        Write(model, MockRepository.CodeFile, renamed);
        string changedTest = MockProject.CreateTestClass(
            "FeeTests",
            "Assert.Equal(\"late fee\", Fee.FormatName());");
        Write(model, MockProject.VisibleTestFile, changedTest);

        AssertPassed(await GradeAsync(model, MockBuildHost.BuildingHiddenTests));
    }

    [Fact]
    public async Task Assert_uncommitted_and_new_files_are_graded()
    {
        Workspace model = CreateMendedCopy();
        const string callsNewFile = "public static int CountNotes() => Notes.Count;";
        string fee = MockProject.MendedFee.Replace(
            "public static int CountNotes() => 1;",
            callsNewFile,
            StringComparison.Ordinal);
        Write(model, MockRepository.CodeFile, fee);
        Write(model, "src/Toolshed/Notes.cs", "public static class Notes { public const int Count = 1; }");
        Write(model, "tests/Toolshed.Tests/NewTests.cs", MockProject.CreateTestClass("NewTests", "Assert.Fail();"));

        Grade grade = await GradeAsync(model);

        Assert.True(grade.HasPassedHidden, grade.Log);
        Assert.Equal(FailReason.CheckFailed, grade.FailReason);
    }

    [Fact]
    public async Task Assert_a_link_in_the_work_is_left_out()
    {
        Workspace model = CreateMendedCopy();
        LinkOrSkip.CreateFolderLink(link: Path.Combine(model.Root, "src", "link"), target: _home.Path);

        AssertPassed(await GradeAsync(model, MockBuildHost.Passing));
    }

    [Fact]
    public async Task Assert_a_hanging_test_ends_as_timed_out()
    {
        Workspace model = CreateCopy();
        string hanging = MockProject.MendedFee.Replace(
            "CountNotes() => 1;",
            "CountNotes() { while (true) { System.Threading.Thread.Sleep(100); } }",
            StringComparison.Ordinal);
        Write(model, MockRepository.CodeFile, hanging);

        Grade grade = await GradeAsync(model, MockBuildHost.BuildingHiddenTests, HangLimit);

        Assert.Equal(FailReason.BuildTimeLimit, grade.FailReason);
        Assert.Contains("Hidden tests: stopped at its time limit", grade.Log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_program_that_does_not_start_stops_the_runner()
    {
        MockBuildHost host = MockBuildHost.Answering(new Ran(new NotStarted("no such program")));

        InvalidOperationException stop =
            await Assert.ThrowsAsync<InvalidOperationException>(() => GradeAsync(CreateMendedCopy(), host));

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
        Write(
            model,
            MockProject.SourceProjectFile,
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup><PackageReference Include="Microsoft.Bcl.AsyncInterfaces" Version="6.0.0" /></ItemGroup>
            </Project>
            """);
        await MockProject.RestoreAsync(model.Root);
    }

    private static void Write(Workspace model, string file, string text) =>
        TestFile.Write(Path.Combine(model.Root, file), text);

    private Workspace CreateCopy() => Workspace.Create(repository.Files, repository.Ticket, _work);

    private Workspace CreateMendedCopy()
    {
        Workspace model = CreateCopy();
        Write(model, MockRepository.CodeFile, MockProject.MendedFee);
        return model;
    }

    private Task<Grade> GradeAsync(Workspace model) => GradeAsync(model, MockBuildHost.BuildingAll);

    private Task<Grade> GradeAsync(Workspace model, IBuildHost host) => GradeAsync(model, host, Generous);

    private Task<Grade> GradeAsync(Workspace model, IBuildHost host, TimeSpan buildLimit) =>
        CreateGrader(host).GradeAsync(repository.Ticket, model, buildLimit);

    private Grader CreateGrader(IBuildHost host) => new Grader(repository.Files, host);
}
