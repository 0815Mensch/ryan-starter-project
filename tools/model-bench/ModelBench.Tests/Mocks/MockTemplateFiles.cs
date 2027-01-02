using ModelBench.Copies;

namespace ModelBench.Tests.Mocks;

internal static class MockTemplateFiles
{
    public static readonly IReadOnlyList<string> Names =
    [
        .. RepositoryFiles.BuildRuleNames,
        "tools/model-bench/project/src/Toolshed.csproj",
        "tools/model-bench/template/package-lock.json",
        "tools/model-bench/template/package.json",
        "tools/pr-status/PrStatus.cs",
        "tools/shared/Shared.cs",
        "tools/wait-job/WaitJob.cs",
    ];

    public static void Write(RepositoryFiles files) => Write(files, Names);

    public static void Write(RepositoryFiles files, IReadOnlyList<string> names)
    {
        foreach (string name in names)
        {
            TestFile.Write(Path.Combine(files.Root, name), "<Project />");
        }
    }
}
