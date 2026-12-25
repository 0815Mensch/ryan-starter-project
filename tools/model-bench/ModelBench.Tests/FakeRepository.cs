namespace ModelBench.Tests;

public sealed class FakeRepository : IDisposable
{
    private readonly string _temporary = Directory.CreateTempSubdirectory("model-bench-test-").FullName;

    public FakeRepository()
    {
        Write("repository/.git/HEAD", "ref: refs/heads/main\n");
        foreach (var file in Workspace.RuleFiles)
        {
            Write($"repository/{file}", $"rules of {file}\n");
        }

        Write("repository/tools/model-bench/project/src/Menu.cs", "soup\n");
        Write("repository/tools/model-bench/project/src/obj/Menu.g.cs", "built\n");
        Write("repository/.claude/skills/coding-guidelines/SKILL.md", "guidelines\n");
        Write("repository/.claude/skills/review-pass/SKILL.md", "review\n");
        Write("repository/tools/model-bench/tickets/2-1-bread/ticket.md", "Add bread.\n");
    }

    public string Root => Path.Combine(_temporary, "repository");

    public string Destination => Path.Combine(_temporary, "copy");

    public string TicketFolder => Path.Combine(Root, "tools", "model-bench", "tickets", "2-1-bread");

    public void Write(string file, string text)
    {
        var path = Path.Combine(_temporary, file);
        Directory.CreateDirectory(Path.Combine(path, ".."));
        File.WriteAllText(path, text);
    }

    public void Dispose() => Folder.Delete(_temporary);
}
