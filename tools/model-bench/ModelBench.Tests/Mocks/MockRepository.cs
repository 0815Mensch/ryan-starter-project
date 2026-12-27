using ModelBench.Copies;

namespace ModelBench.Tests.Mocks;

internal sealed class MockRepository : IDisposable
{
    public const string TicketName = "2-1-sample";

    public const string CodeFile = "src/Toolshed/Fee.cs";

    public const string StartLine = "    public const int Cents = 5;";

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
        Write("Directory.Build.props", "<Project />");
        Write(".editorconfig", "root = true");
        Write(".gitignore", "bin/", "obj/");
        Write(".gitattributes", "*.sh text eol=lf");
        Write("CodeMetricsConfig.txt", "CA1502: 12");
        Write("SonarLint.xml", "<AnalysisInput />");
        Write("global.json", "{}");
        Write("CLAUDE.md", "@AGENTS.md");
        Write("AGENTS.md", "# Agent instructions");
        Write(".claude/skills/coding-guidelines/SKILL.md", "# Coding guidelines");
    }

    private void WriteProject()
    {
        Write(
            Project + CodeFile,
            "namespace Toolshed;",
            "public static class Fee",
            "{",
            "    public const int Cents = 50;",
            "}");
        Write(Project + "src/Toolshed/bin/Old.txt", "build output");
        Write(Project + "src/Toolshed/obj/Old.txt", "build output");
        Write(Project + "src/.git/config", "[core]");
    }

    private void WriteTicket()
    {
        Write(TicketFolder + "ticket.md", TicketTitle);
        Write(TicketFolder + "hidden/" + HiddenFile, "// hidden");
        Write(TicketFolder + "reference.diff", "");
        Write(
            TicketFolder + "start.diff",
            $"diff --git a/{CodeFile} b/{CodeFile}",
            $"--- a/{CodeFile}",
            $"+++ b/{CodeFile}",
            "@@ -3,3 +3,3 @@",
            " {",
            "-    public const int Cents = 50;",
            "+" + StartLine,
            " }");
    }

    private void Write(string file, params string[] lines)
    {
        string path = Path.Combine(_folder.Path, file);
        Directory.CreateDirectory(Path.Combine(path, ".."));
        File.WriteAllText(path, string.Concat(lines.Select(line => line + _lineEnd)));
    }
}
