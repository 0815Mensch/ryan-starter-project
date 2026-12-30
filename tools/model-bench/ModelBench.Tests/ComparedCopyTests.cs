using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sandbox;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ComparedCopyTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-written");

    private readonly TemporaryFolder _compared = TemporaryFolder.Create("test-compared");

    private readonly string _installMark;

    private readonly Workspace _written;

    public ComparedCopyTests()
    {
        MockSkills.Write(_repository.Files);
        _installMark = Path.Combine(_work.Path, "installed");
        TestFile.Write(
            Path.Combine(_repository.Files.Root, ".githooks/install"),
            $"echo installed >> '{_installMark.Replace('\\', '/')}'\n");
        _written = Workspace.Create(_repository.Files, _repository.ReadTicket(), _work, CopyKind.WithSkills);
    }

    public void Dispose()
    {
        _repository.Dispose();
        _work.Dispose();
        _compared.Dispose();
    }

    [Fact]
    public void Assert_a_taken_over_copy_has_the_skills_but_no_origin_and_no_hook() =>
        AssertHasSkillsButNoOriginAndNoHook(Takeover.Create(_written, _compared).Copy);

    [Fact]
    public void Assert_a_copy_made_to_compare_has_the_skills_but_no_origin_and_no_hook() =>
        AssertHasSkillsButNoOriginAndNoHook(
            Workspace.CreateToCompare(_repository.Files, _repository.ReadTicket(), _compared, _written.Kind));

    [Fact]
    public async Task Assert_grading_installs_no_hook()
    {
        Grader grader = new Grader(_repository.Files, MockBuildHost.Passing);

        CheckGrade check = await grader.CheckAsync(_repository.ReadTicket(), _written, TimeSpan.FromMinutes(1));

        Assert.True(check.HasPassed, check.Log);
        AssertOnlyTheWrittenCopyInstalledItsHook();
    }

    private void AssertHasSkillsButNoOriginAndNoHook(Workspace copy)
    {
        Assert.True(File.Exists(Path.Combine(copy.Root, "AGENTS.md")));
        Assert.False(Directory.Exists(copy.OriginFolder));
        Assert.Equal("", Git.Run(copy.Root, copy.GitEnvironment, "remote"));
        AssertOnlyTheWrittenCopyInstalledItsHook();
    }

    private void AssertOnlyTheWrittenCopyInstalledItsHook() =>
        Assert.Equal("installed\n", File.ReadAllText(_installMark));
}
