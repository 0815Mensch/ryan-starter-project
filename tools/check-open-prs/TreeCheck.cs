using System.Diagnostics;

namespace Tools;

internal static class TreeCheck
{
    private const int ShownLines = 15;

    public static Verdict CheckWithMain(string tree, string mainCommit, string log)
    {
        // Git asks for a name even here, where nothing gets committed.
        Verdict taken = TakeMain(
            tree,
            mainCommit,
            "-c",
            "user.name=check-open-prs",
            "-c",
            "user.email=check-open-prs@localhost",
            "merge",
            "-q",
            "--no-ff",
            "--no-commit");
        return taken is Passed ? Check(tree, log) : taken;
    }

    public static Verdict TakeMain(string tree, string mainCommit, params string[] mergeCommand)
    {
        ProgramRun merge = ProgramRun.Start("git", ["-C", tree, .. mergeCommand, mainCommit]);
        if (merge.ExitCode == 0)
        {
            return new Passed();
        }

        string[] conflicts = ReadConflictingFiles(tree);
        return conflicts.Length > 0
            ? new Failed($"conflicts with main: {string.Join(", ", conflicts)}")
            : new MergeRefused($"cannot take main: {merge.FirstErrorLine}");
    }

    public static Verdict Check(string tree, string log)
    {
        ProcessStartInfo start = new ProcessStartInfo("sh", ["-c", "exec sh .githooks/check 2>&1"])
        {
            WorkingDirectory = tree,
        };
        ProgramRun check = ProgramRun.Start(start);
        return check.ExitCode == 0
            ? new Passed()
            : new Failed(WriteLog(reason: "fails the check with main", output: check.Output, log: log));
    }

    public static string WriteLog(string reason, string output, string log)
    {
        File.WriteAllText(log, output);
        IEnumerable<string> lastLines = output.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n')
            .TakeLast(ShownLines);
        return $"{reason}, all output in {log}:\n{string.Join("\n", lastLines)}";
    }

    private static string[] ReadConflictingFiles(string tree) =>
        ProgramRun.ReadOutput(
                "git",
                "-C",
                tree,
                "-c",
                "core.quotePath=false",
                "diff",
                "--name-only",
                "--diff-filter=U")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
}

internal abstract record Verdict(string State, string Report);

internal sealed record Passed(string Report = "") : Verdict(State: "passed", Report);

internal sealed record Failed(string Report) : Verdict(State: "failed", Report);

// Git stopped the merge although no file conflicts, such as for a hook that refuses it.
internal sealed record MergeRefused(string Report) : Verdict(State: "failed", Report);

internal sealed record Unknown(string Report) : Verdict(State: "unknown", Report);
