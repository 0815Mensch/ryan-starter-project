using ModelBench.Copies;

namespace ModelBench.Tests.Mocks;

internal sealed class MockRepository : IDisposable
{
    public const string TicketName = "2-1-sample";

    public const string CodeFile = "src/Toolshed/Fee.cs";

    public const string StartLine = "    public const int Cents = 5;";

    public const string ProjectLine = "    public const int Cents = 50;";

    public const string HiddenFile = "HiddenFeeTests.cs";

    public const string TicketTitle = "# Late fee";

    private const string Project = "tools/model-bench/project/";

    private const string TicketFolder = "tools/model-bench/tickets/" + TicketName + "/";

    private readonly TemporaryFolder _folder;

    private readonly string _lineEnd;

    private MockRepository(TemporaryFolder folder, string lineEnd)
    {
        _folder = folder;
        _lineEnd = lineEnd;
    }

    public RepositoryFiles Files => new RepositoryFiles(_folder.Path);

    public static MockRepository Create(string lineEnd)
    {
        MockRepository repository = new MockRepository(TemporaryFolder.Create("mock-repository"), lineEnd);
        repository.WriteRootFiles();
        repository.WriteProject();
        repository.WriteTicket();
        return repository;
    }

    public Ticket ReadTicket() => Assert.Single(Ticket.ReadAll(Files.BenchFolder));

    public void Dispose() => _folder.Dispose();

    private void WriteRootFiles()
    {
        WriteRepositoryFile("Directory.Build.props", "<Project />");
        WriteRepositoryFile(".editorconfig", "root = true");
        WriteRepositoryFile(".gitignore", "bin/", "obj/");
        WriteRepositoryFile(".gitattributes", "*.sh text eol=lf");
        WriteRepositoryFile("CodeMetricsConfig.txt", "CA1502: 12");
        WriteRepositoryFile("SonarLint.xml", "<AnalysisInput />");
        WriteRepositoryFile("global.json", "{}");
        WriteRepositoryFile("CLAUDE.md", "@AGENTS.md");
        WriteRepositoryFile("AGENTS.md", "# Agent instructions");
        WriteRepositoryFile(".claude/skills/coding-guidelines/SKILL.md", "# Coding guidelines");
    }

    private void WriteProject()
    {
        WriteRepositoryFile(
            Project + CodeFile,
            "namespace Toolshed;",
            "public static class Fee",
            "{",
            ProjectLine,
            "}");
        WriteRepositoryFile(Project + "src/Toolshed/bin/Old.txt", "build output");
        WriteRepositoryFile(Project + "src/Toolshed/obj/Old.txt", "build output");
        WriteRepositoryFile(Project + "src/.git/config", "[core]");
    }

    private void WriteTicket()
    {
        WriteRepositoryFile(TicketFolder + "ticket.md", TicketTitle);
        WriteRepositoryFile(TicketFolder + "hidden/" + HiddenFile, "// hidden");
        WriteRepositoryFile(TicketFolder + "reference.diff", "");
        WriteRepositoryFile(
            TicketFolder + "start.diff",
            $"diff --git a/{CodeFile} b/{CodeFile}",
            $"--- a/{CodeFile}",
            $"+++ b/{CodeFile}",
            "@@ -3,3 +3,3 @@",
            " {",
            "-" + ProjectLine,
            "+" + StartLine,
            " }");
    }

    private void WriteRepositoryFile(string file, params string[] lines)
    {
        string text = string.Concat(lines.Select(line => line + _lineEnd));
        TestFile.Write(path: Path.Combine(_folder.Path, file), text: text);
    }
}
