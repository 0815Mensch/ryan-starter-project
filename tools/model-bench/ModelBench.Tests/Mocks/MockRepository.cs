using System.Globalization;
using ModelBench.Copies;

namespace ModelBench.Tests.Mocks;

internal sealed class MockRepository : IDisposable
{
    public const string TicketName = "2-1-sample";

    public const string CodeFile = "src/Toolshed/Fee.cs";

    public const string StartLine = "    public const int Cents = 5;";

    public const string ProjectLine = "    public const int Cents = 50;";

    public const string PlantedLine = "The fee is one cent too high.";

    public const string HiddenFile = "HiddenFeeTests.cs";

    public const string TicketTitle = "# Late fee";

    public const string SpecText = "# Approved spec of the late fee";

    public const string Criterion = "- [ ] 1. Given a late tool, then the fee is 50 cents.";

    public const string FinalSpecMark = "The finalized text of the late fee.";

    public const string InstructionsStartLine =
        "\"Start as master session like the project says\": load the skill `coordinating-subagents` "
        + "and begin with \"Starting as the master session\".";

    public const string FirstSessionBullet =
        "- If the git remote is not `0815Mensch/ryan-starter-project`, read the section \"First reply\".";

    public const string LastLineBullet =
        "- Send no messages. Your last turn ends with one line, and nothing follows it: `READY <PR URL>`.";

    public const string Instructions =
        "# Agent instructions\n\n"
        + "For any coding assistant and model working in this repository.\n\n"
        + InstructionsStartLine
        + "\n\n## First session (delete when setup is done)\n\n"
        + FirstSessionBullet
        + "\n\n## Keep calls small\n\n"
        + "- Every call re-reads the whole context, so read only the part of a file you need.\n\n"
        + LastLineBullet
        + "\n";

    private const string Project = "tools/model-bench/project/";

    private const string TicketsFolder = "tools/model-bench/tickets/";

    public static readonly IReadOnlyList<string> FinalSpecLines =
        ["# Late fee", "## Description", FinalSpecMark, "## Acceptance criteria"];

    public static readonly string FinalSpecText = string.Concat(FinalSpecLines.Select(line => line + "\n"));

    private static readonly string[] ChangeToMended =
        MockDiff.ChangeCents(from: StartLine, lineAfter: "}", to: ProjectLine);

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
        repository.AddTicket(TicketName);
        repository.CreateGitRepository();
        return repository;
    }

    public Ticket ReadTicket() => Assert.Single(Ticket.ReadAll(Files.BenchFolder));

    public void AddTicket(string name)
    {
        AddTicketWithoutReference(name);
        WriteRepositoryFile(TicketsFolder + name + "/reference.diff", ChangeToMended);
    }

    public void AddTicketWithoutReference(string name) => WriteTicket(TicketsFolder + name + "/");

    public Ticket AddPlantedChanges(string name)
    {
        foreach (int number in Enumerable.Range(1, 2))
        {
            string planted = TicketsFolder + name + "/planted-" + number.ToString(CultureInfo.InvariantCulture);
            string cents = (50 + number).ToString(CultureInfo.InvariantCulture);
            WriteRepositoryFile(
                planted + ".diff",
                MockDiff.ChangeCents(from: ProjectLine, lineAfter: "}", to: $"    public const int Cents = {cents};"));
            WriteRepositoryFile(planted + ".md", PlantedLine);
        }

        return Ticket.ReadAll(Files.BenchFolder).Single(ticket => ticket.Name == name);
    }

    public void Dispose() => _folder.Dispose();

    public string CommitAll()
    {
        RunGit("add", "--all");
        RunGit("commit", "--quiet", "--allow-empty", "--message", "Mock repository");
        return RunGit("rev-parse", "HEAD").Trim();
    }

    private void CreateGitRepository()
    {
        RunGit("init", "--quiet");
        RunGit("commit", "--quiet", "--allow-empty", "--message", "Mock repository");
    }

    private string RunGit(params string[] arguments)
    {
        using TemporaryFolder settings = TemporaryFolder.Create("mock-git");
        return Git.Run(Files.Root, Git.CreateBenchEnvironment(settings), arguments);
    }

    private void WriteRootFiles()
    {
        WriteRepositoryFile("Directory.Build.props", "<Project />");
        WriteRepositoryFile(".editorconfig", "root = true");
        WriteRepositoryFile(".gitignore", "bin/", "obj/");
        WriteRepositoryFile(".gitattributes", "*.sh text eol=lf");
        WriteRepositoryFile("Analyzers.globalconfig", "is_global = true");
        WriteRepositoryFile("CodeMetricsConfig.txt", "CA1502: 12");
        WriteRepositoryFile("SonarLint.xml", "<AnalysisInput />");
        WriteRepositoryFile("global.json", "{}");
        WriteRepositoryFile("CLAUDE.md", "@AGENTS.md");
        TestFile.Write(
            path: Path.Combine(_folder.Path, "AGENTS.md"),
            text: Instructions.Replace("\n", _lineEnd, StringComparison.Ordinal));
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

    private void WriteTicket(string folder)
    {
        WriteRepositoryFile(folder + "ticket.md", TicketTitle);
        WriteRepositoryFile(folder + "spec.md", SpecText);
        WriteRepositoryFile(folder + "final-spec.md", [.. FinalSpecLines]);
        WriteRepositoryFile(folder + "hidden/" + HiddenFile, "// hidden");
        WriteRepositoryFile(
            folder + "start.diff",
            MockDiff.ChangeCents(from: ProjectLine, lineAfter: "}", to: StartLine));
    }

    public void AddProjectFile(string file, string line) => WriteRepositoryFile(Project + file, line);

    private void WriteRepositoryFile(string file, params string[] lines)
    {
        string text = string.Concat(lines.Select(line => line + _lineEnd));
        TestFile.Write(path: Path.Combine(_folder.Path, file), text: text);
    }
}
