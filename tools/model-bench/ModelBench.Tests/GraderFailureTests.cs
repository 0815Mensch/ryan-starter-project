using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class GraderFailureTests(GraderFixture repository) : IClassFixture<GraderFixture>, IDisposable
{
    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-graded");

    public void Dispose() => _work.Dispose();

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
}
