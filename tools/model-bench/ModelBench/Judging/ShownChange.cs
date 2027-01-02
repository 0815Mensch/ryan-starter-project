using ModelBench.Copies;
using ModelBench.Running;

namespace ModelBench.Judging;

public sealed record ShownChange(CodeChange Change, string Text) : IScoredText
{
    private const string LineIndent = "    ";

    private static readonly string[] CodeFolders = ["src/", "tests/"];

    public static string Frame { get; } =
        JoinBlocks([PromptFrame.Scored, WriteFile(PromptFrame.Path, PromptFrame.Scored)]);

    public static ShownChange Of(RepositoryFiles files, Ticket ticket, CodeChange change)
    {
        if (change.IsTooLong)
        {
            throw CreateTooLong(ticket);
        }

        string text = JoinBlocks([change.Text.TrimEnd(), .. ShowTouchedFiles(files, ticket, change)]);
        return ScoredSize.IsTooLong(text)
            ? throw CreateTooLong(ticket)
            : new ShownChange(Change: change, Text: text);
    }

    private static InvalidOperationException CreateTooLong(Ticket ticket) =>
        new InvalidOperationException($"A change of {ticket.Name} is too long for the judge.");

    private static string[] ShowTouchedFiles(RepositoryFiles files, Ticket ticket, CodeChange change)
    {
        if (change.Diff.Length == 0)
        {
            return [];
        }

        using TemporaryFolder folder = TemporaryFolder.Create("judge-change");
        Workspace copy = Workspace.CreateToCompare(files, ticket, folder, comparedWith: CopyKind.WithSkills);
        string diffFile = Path.Combine(folder.Path, "change.diff");
        File.WriteAllText(diffFile, change.Diff);
        return [.. ListShownFiles(copy, ticket, diffFile).Select(path => ShowFile(copy.Root, path))];
    }

    public static IReadOnlyList<string> ListShownFiles(Workspace copy, Ticket ticket, string diffFile)
    {
        IReadOnlySet<string> links = Apply(copy, diffFile, ticket);
        return
        [
            .. ListTouched(copy, diffFile).Where(path => !links.Contains(path) && IsFileNoLink(copy.Root, path)),
        ];
    }

    private static IReadOnlySet<string> Apply(Workspace copy, string diffFile, Ticket ticket)
    {
        try
        {
            return copy.ApplyAndListLinks(diffFile);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException(
                $"A change of {ticket.Name} does not apply to its start: {exception.Message}",
                exception);
        }
    }

    private static IEnumerable<string> ListTouched(Workspace copy, string diffFile) =>
        Git.Run(copy.Root, copy.GitEnvironment, "apply", "--numstat", "-z", diffFile)
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t', count: 3)[2])
            .Where(path => Array.Exists(CodeFolders, folder => path.StartsWith(folder, StringComparison.Ordinal)))
            .Order(StringComparer.Ordinal);

    private static bool IsFileNoLink(string root, string path)
    {
        string[] parts = path.Split('/');
        return File.Exists(Path.Combine(root, path))
            && Enumerable.Range(1, parts.Length).All(length => !IsLink(Path.Combine([root, .. parts[..length]])));
    }

    private static bool IsLink(string entry) => FileSystemEntries.IsLink(File.GetAttributes(entry));

    private static string JoinBlocks(string[] blocks) => string.Join("\n\n", blocks);

    private static string ShowFile(string root, string path) => WriteFile(
        path.ReplaceLineEndings(" "),
        CodeChange.EscapeStrayLineBreaks(File.ReadAllText(Path.Combine(root, path))));

    private static string WriteFile(string path, string text)
    {
        IEnumerable<string> lines = text.TrimEnd().Split('\n').Select(line => LineIndent + line);
        return ReviewRules.TagFile(path, string.Join('\n', lines));
    }
}
