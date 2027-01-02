using System.Formats.Tar;
using ModelBench.Copies;
using ModelBench.Running;

namespace ModelBench.Sandbox;

// The install scripts of the wrappers can read all of it, and send it away through the hosts open to them.
public static class TemplateFiles
{
    public const string WrapperFolder = "tools/model-bench/template";

    private const string ToolsFolder = "tools/";

    public static readonly IReadOnlyList<string> Paths =
    [
        .. RepositoryFiles.BuildRuleNames,
        "tools/model-bench/project",
        $"{WrapperFolder}/package.json",
        $"{WrapperFolder}/package-lock.json",
        .. SkillCopy.Paths.Where(path => path.StartsWith(ToolsFolder, StringComparison.Ordinal)),
    ];

    public static void Export(RepositoryFiles files, string folder)
    {
        using TemporaryFolder archiveFolder = TemporaryFolder.Create("template-archive");
        string archive = Path.Combine(archiveFolder.Path, "repository.tar");
        Git.Run(
            files.Root,
            new Dictionary<string, string>(),
            ["archive", $"--output={archive}", "HEAD", "--", .. Paths]);
        TarFile.ExtractToDirectory(archive, folder, overwriteFiles: false);
    }
}
