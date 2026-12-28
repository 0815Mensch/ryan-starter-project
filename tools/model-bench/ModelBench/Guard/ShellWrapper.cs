namespace ModelBench.Guard;

public sealed record ShellWrapper(IReadOnlyList<string> Words)
{
    public static readonly ShellWrapper None = new ShellWrapper([]);

    public string Wrap(string command) =>
        Words.Count == 0
            ? command
            : $"{string.Join(' ', Words.Select(Quote))} bash -c {Quote(command)}";

    private static string Quote(string word) => $"'{word.Replace("'", @"'\''", StringComparison.Ordinal)}'";
}
