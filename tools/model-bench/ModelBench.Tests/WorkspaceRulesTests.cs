using ModelBench.Copies;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

[Collection(ProcessEnvironment.Name)]
public sealed class WorkspaceRulesTests : IDisposable
{
    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _other = TemporaryFolder.Create("test-rules");

    public void Dispose()
    {
        _repository.Dispose();
        _other.Dispose();
    }

    [Theory]
    [InlineData(".git")]
    [InlineData(".globalconfig")]
    [InlineData("Directory.Build.rsp")]
    [InlineData("Directory.Build.props")]
    [InlineData("Directory.Build.targets")]
    [InlineData("Directory.Solution.props")]
    [InlineData("Directory.Solution.targets")]
    [InlineData("Directory.Packages.props")]
    [InlineData(".editorconfig")]
    [InlineData("global.json")]
    [InlineData("NuGet.config")]
    public void Assert_a_copy_inside_a_repository_or_under_rule_files_is_refused(string name)
    {
        string marker = Path.Combine(_other.Path, name);
        File.WriteAllText(marker, "");
        using TemporaryFolder below = CreateBelow(_other.Path);

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(
            () => Workspace.Create(_repository.Files, _repository.ReadTicket(), below));

        // Windows finds NuGet.config under the name nuget.config too, and the message then says that name.
        Assert.Contains(marker, refusal.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static TemporaryFolder CreateBelow(string temp)
    {
        TemporaryFolder? folder = null;
        ProcessEnvironment.RunWith(
            variable: ProcessEnvironment.TempVariable,
            value: temp,
            action: () => folder = TemporaryFolder.Create("test-below"));
        Assert.NotNull(folder);
        return folder;
    }
}
