namespace ModelBench.Guard;

public sealed record ShellWrapper(IReadOnlyList<string> Words)
{
    public static readonly ShellWrapper None = new ShellWrapper([]);

    private const string SandboxNote =
        "Each of your shell commands runs in a new sandbox without a network. It starts in your folder, and only what "
        + "it writes there is kept: `/tmp` is empty when it starts and gone when it ends. Your file tools do not see "
        + "that `/tmp`. Write a file you want to read later into your folder, and delete it when you are done. "
        + "Ignore the line below about a temporary folder: temporary files go into your folder too. `git add` and "
        + "`git commit` do not work there and are not needed.\n\n";

    private const string WorkFolderNote =
        "Each of your shell commands runs in a new sandbox without a network. It starts in your folder. What it writes "
        + "there, in `../origin.git` and in the temporary folder `../tmp`, which `TMPDIR` names, is kept. `/tmp` is "
        + "empty when it starts and gone when it ends, and your file tools do not see it. `git commit`, `fetch`, "
        + "`clone` and `push` to `origin` work. `.claude`, `.githooks`, the root's `tools/` and git's settings and "
        + "hooks cannot be changed: a line that git could not write its config file is no failure. Symbolic links "
        + "cannot be made.\n\n";

    public bool KeepsWorkFolder { get; init; }

    public bool IsSandbox => Words.Count > 0;

    public string PromptNote => (IsSandbox, KeepsWorkFolder) switch
    {
        (false, _) => "",
        (_, true) => WorkFolderNote,
        _ => SandboxNote,
    };

    public string Wrap(string command) =>
        IsSandbox
            ? $"{FormatWords()} bash -c {Quote(command)}"
            : command;

    public string FormatWords() => string.Join(' ', Words.Select(Quote));

    private static string Quote(string word) => $"'{word.Replace("'", @"'\''", StringComparison.Ordinal)}'";
}
