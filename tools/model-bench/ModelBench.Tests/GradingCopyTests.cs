using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

[Collection(BuildTests.Name)]
public sealed class GradingCopyTests(GraderFixture repository) : IClassFixture<GraderFixture>, IDisposable
{
    private const string ChangedText = "changed by the model";

    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-graded");

    private readonly TemporaryFolder _home = TemporaryFolder.Create("test-home");

    public void Dispose()
    {
        _work.Dispose();
        _home.Dispose();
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

        await repository.GradeAsync(repository.CreateMendedCopy(_work), host);

        Assert.All(staged, files => Assert.Contains("packages.lock.json", files, StringComparison.Ordinal));
        Assert.Equal(2, staged.Count);
    }

    [Fact]
    public async Task Assert_a_build_keeps_its_temporary_files_in_a_folder_of_the_runner()
    {
        List<string> folders = [];
        MockBuildHost host = new MockBuildHost(command =>
        {
            folders.AddRange(new[] { "TMPDIR", "TEMP", "TMP" }
                .Select(name => command.Environment[name])
                .Where(Directory.Exists));
            return MockBuildHost.Passing.RunAsync(command.Folder, command);
        });

        await repository.GradeAsync(repository.CreateMendedCopy(_work), host);

        Assert.Equal(6, folders.Count);
        Assert.DoesNotContain(Path.TrimEndingDirectorySeparator(Path.GetTempPath()), folders);
    }

    [Fact]
    public async Task Assert_rule_files_reach_the_build_as_in_the_start()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        string[] restored = [".editorconfig", "global.json"];
        string[] startTexts = ReadTexts(model.Root, restored);
        string[] rules =
        [
            ".EditorConfig",
            "CLAUDE.md",
            "AGENTS.md",
            "src/directory.build.targets",
            ".claude/settings.json",
            "tools/helper.cs",
        ];
        DeleteAndWriteAnew(model, deleted: restored, written: rules);
        List<string> builtFromModel = [];
        List<string[]> builtTexts = [];
        MockBuildHost host = new MockBuildHost(command =>
        {
            builtFromModel.AddRange(rules.Where(rule => HasText(Path.Combine(command.Folder, rule), ChangedText)));
            builtTexts.Add(ReadTexts(command.Folder, restored));
            return MockBuildHost.Passing.RunAsync(command.Folder, command);
        });

        Grade grade = await repository.GradeAsync(model, host);

        Assert.Empty(builtFromModel);
        Assert.Equal([startTexts, startTexts], builtTexts);
        Assert.True(grade.HasTouchedRules);
    }

    // Written over, a file keeps its old name where names ignore case, so it is deleted first.
    private static void DeleteAndWriteAnew(Workspace model, string[] deleted, string[] written)
    {
        foreach (string file in deleted)
        {
            File.Delete(Path.Combine(model.Root, file));
        }

        foreach (string file in written)
        {
            GraderFixture.Write(model, file, ChangedText);
        }
    }

    private static string[] ReadTexts(string folder, string[] files) =>
        [.. files.Select(file => File.ReadAllText(Path.Combine(folder, file)))];

    private static bool HasText(string file, string text) => File.Exists(file) && File.ReadAllText(file) == text;

    [Fact]
    public async Task Assert_both_builds_get_the_code_of_a_source_folder_renamed_by_case()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        string moved = Path.Combine(model.Root, "moved");
        Directory.Move(Path.Combine(model.Root, "src"), moved);
        Directory.Move(moved, Path.Combine(model.Root, "Src"));
        List<string> builtCode = [];
        MockBuildHost host = new MockBuildHost(command =>
        {
            builtCode.AddRange(Directory
                .EnumerateFiles(command.Folder, Path.GetFileName(MockRepository.CodeFile), SearchOption.AllDirectories)
                .Select(File.ReadAllText));
            return MockBuildHost.Passing.RunAsync(command.Folder, command);
        });

        await repository.GradeAsync(model, host);

        Assert.Equal([MockProject.MendedFee, MockProject.MendedFee], builtCode);
    }

    [Fact]
    public async Task Assert_code_run_by_the_hidden_tests_cannot_change_what_is_checked()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        List<string> checkedCode = [];
        MockBuildHost host = new MockBuildHost(command =>
        {
            checkedCode.Add(File.ReadAllText(Path.Combine(command.Folder, MockRepository.CodeFile)));
            GraderFixture.Write(model, MockRepository.CodeFile, "changed by the tests");
            return MockBuildHost.Passing.RunAsync(command.Folder, command);
        });

        await repository.GradeAsync(model, host);

        Assert.Equal([MockProject.MendedFee, MockProject.MendedFee], checkedCode);
    }

    [Fact]
    public async Task Assert_code_run_by_the_hidden_tests_finds_no_folder_of_the_check()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        string markFile = $"src/{Guid.NewGuid():N}.txt";
        GraderFixture.Write(model, markFile, "only in this work");
        List<int> foldersDuringEachBuild = [];
        MockBuildHost host = new MockBuildHost(command =>
        {
            string allFolders = Path.Combine(command.Folder, "..", "..");
            foldersDuringEachBuild.Add(Directory
                .EnumerateDirectories(allFolders, "grade-*")
                .Count(folder => File.Exists(Path.Combine(folder, "copy", markFile))));
            return MockBuildHost.Passing.RunAsync(command.Folder, command);
        });

        await repository.GradeAsync(model, host);

        Assert.Equal([1, 1], foldersDuringEachBuild);
    }

    [Fact]
    public async Task Assert_a_link_in_the_work_is_left_out()
    {
        Workspace model = repository.CreateMendedCopy(_work);
        LinkOrSkip.CreateFolderLink(link: Path.Combine(model.Root, "src", "link"), target: _home.Path);

        Grade grade = await repository.GradeAsync(model, MockBuildHost.Passing);

        Assert.True(grade.FailReason == FailReason.None, grade.Log);
    }
}
