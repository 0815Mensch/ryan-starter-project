using ModelBench.Copies;

namespace ModelBench.Tests.Mocks;

internal sealed class MockRepository : IDisposable
{
    public const string TicketName = "2-1-sample";

    public const string CodeFile = "src/Toolshed/Fee.cs";

    public const string StartLine = "    public const int Cents = 5;";

    public const string MendedLine = "    public const int Cents = 50;";

    public const string HiddenFile = "HiddenFeeTests.cs";

    public const string TicketTitle = "# Late fee";

    private const string Project = "tools/model-bench/project/";

    private const string TicketsFolder = "tools/model-bench/tickets/";

    private const string TicketFolder = TicketsFolder + TicketName + "/";

    private static readonly string[] ChangeToMended =
        MockDiff.ChangeCents(from: StartLine, lineAfter: "}", to: MendedLine);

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
        repository.WriteTicket(TicketFolder);
        repository.Write(TicketFolder + "reference.diff", ChangeToMended);
        return repository;
    }

    public Ticket ReadTicket() => Assert.Single(Ticket.ReadAll(Files.BenchFolder));

    public void AddTicketWithoutReference(string name) => WriteTicket(TicketsFolder + name + "/");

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
            MendedLine,
            "}");
        Write(Project + "src/Toolshed/bin/Old.txt", "build output");
        Write(Project + "src/Toolshed/obj/Old.txt", "build output");
        Write(Project + "src/.git/config", "[core]");
    }

    private void WriteTicket(string folder)
    {
        Write(folder + "ticket.md", TicketTitle);
        Write(folder + "hidden/" + HiddenFile, "// hidden");
        Write(folder + "start.diff", MockDiff.ChangeCents(from: MendedLine, lineAfter: "}", to: StartLine));
    }

    private void Write(string file, params string[] lines)
    {
        string text = string.Concat(lines.Select(line => line + _lineEnd));
        TestFile.Write(path: Path.Combine(_folder.Path, file), text: text);
    }
}
