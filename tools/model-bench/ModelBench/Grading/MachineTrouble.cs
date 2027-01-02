using ModelBench.Sessions;

namespace ModelBench.Grading;

// A model can cause or print every sign, so a sign only ever leads to another try.
public static class MachineTrouble
{
    private const int KilledExitCode = 137; // 128 and the number of the signal, as a shell gives it.

    private const int EndedExitCode = 143;

    private static readonly string[] Texts =
    [
        "Killed",
        "without a corresponding test session end", // What dotnet test says of a test program that was killed.
        "MSB4166", // A part of the build ended too early.
        "No space left on device",
        "not enough space on the disk",
        "Out of memory",
        "OutOfMemoryException",
        "Insufficient memory",
        "Cannot allocate memory",
        "paging file is too small",
    ];

    public static bool ShowsIn(BuildRun run) => run switch
    {
        Ran { Outcome: FilledDisk } => true,
        Ran { Outcome: Finished { ExitCode: 0 } } => false,
        Ran { Outcome: Finished { ExitCode: KilledExitCode or EndedExitCode } } => true,
        Ran { Outcome: Finished finished } ran =>
            ran.Warning.Length > 0 || HasText(finished.Output) || HasText(finished.Errors),
        _ => false,
    };

    private static bool HasText(string output) =>
        Array.Exists(Texts, text => output.Contains(text, StringComparison.Ordinal));
}
