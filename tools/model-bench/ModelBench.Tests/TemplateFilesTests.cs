using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class TemplateFilesTests : IDisposable
{
    private readonly TemporaryFolder _repository = TemporaryFolder.Create("test-repository");

    private readonly TemporaryFolder _shared = TemporaryFolder.Create("test-shared");

    public void Dispose()
    {
        _repository.Dispose();
        _shared.Dispose();
    }

    [Fact]
    public void Assert_the_template_gets_only_the_files_its_build_needs()
    {
        RepositoryFiles files = new RepositoryFiles(_repository.Path);
        MockTemplateFiles.Write(files);
        MockTemplateFiles.Write(
            files,
            [
                "AGENTS.md",
                ".claude/settings.json",
                "src/Starter.Core/Starter.Core.csproj",
                "tools/jira/Jira.cs",
                "tools/model-bench/ModelBench/ModelBench.csproj",
                "tools/model-bench/template/prepare.cs",
                "tools/model-bench/tickets/1-1-fee/hidden/FeeTests.cs",
            ]);
        Commit();

        TemplateFiles.Export(files, _shared.Path);

        string[] exported =
        [
            .. Directory.EnumerateFiles(_shared.Path, "*", SearchOption.AllDirectories)
                .Select(file => Path.GetRelativePath(_shared.Path, file).Replace('\\', '/')),
        ];
        Assert.Equal(
            MockTemplateFiles.Names.Order(StringComparer.Ordinal),
            exported.Order(StringComparer.Ordinal));
    }

    private void Commit()
    {
        IReadOnlyDictionary<string, string> bench = Git.CreateBenchEnvironment(_repository);
        Git.Run(_repository.Path, bench, "init", "--quiet");
        Git.Run(_repository.Path, bench, "add", "--all");
        Git.Run(_repository.Path, bench, "commit", "--quiet", "--message", "Start");
    }
}
