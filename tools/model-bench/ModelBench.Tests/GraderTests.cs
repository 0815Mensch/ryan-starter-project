using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Tests.Mocks;
using static ModelBench.Tests.GraderFixture;

namespace ModelBench.Tests;

public sealed class GraderTests(GraderFixture repository) : IClassFixture<GraderFixture>, IDisposable
{
    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-graded");

    public void Dispose() => _work.Dispose();

    [Fact]
    public async Task Assert_right_work_passes_both()
    {
        Workspace model = repository.CreateMendedCopy(_work);

        Grade grade = await repository.GradeAsync(model, MockBuildHost.BuildingAll);

        AssertPassed(grade);
        Assert.False(grade.HasTouchedRules);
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
}
