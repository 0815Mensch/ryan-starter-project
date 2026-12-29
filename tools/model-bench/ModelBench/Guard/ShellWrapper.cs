namespace ModelBench.Guard;

public sealed record ShellWrapper(IReadOnlyList<string> Words)
{
    public static readonly ShellWrapper None = new ShellWrapper([]);

    private const string SandboxNote =
        "Each of your shell commands runs in a new sandbox without a network. It starts in your folder, and only what "
        + "it writes there is kept: `/tmp` is empty when it starts and gone when it ends. Your file tools do not see "
        + "that `/tmp`. Write a file you want to read later into your folder, and delete it when you are done.\n\n";

    public bool IsSandbox => Words.Count > 0;

    public string PromptNote => IsSandbox ? SandboxNote : "";

    public string Wrap(string command) =>
        IsSandbox
            ? $"{string.Join(' ', Words.Select(Quote))} bash -c {Quote(command)}"
            : command;

    private static string Quote(string word) => $"'{word.Replace("'", @"'\''", StringComparison.Ordinal)}'";
}
