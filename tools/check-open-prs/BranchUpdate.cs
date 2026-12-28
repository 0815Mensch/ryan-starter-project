namespace Tools;

internal static class BranchUpdate
{
    private const string HookInMain = ".githooks/pre-push";

    // The pre-push hook checks only commits that hold this file.
    private const string FileTheHookAsksFor = "global.json";

    // The pre-push hook starts its refusals with this, followed by the commit it refuses.
    private const string HookRefusal = "pre-push: refused, ";

    public static bool IsHookInstalled(string mainCommit)
    {
        string hook = ProgramRun.ReadOutput(
                "git",
                "rev-parse",
                "--path-format=absolute",
                "--git-path",
                "hooks/pre-push")
            .Trim();
        return File.Exists(hook) && IsExecutable(hook) && HoldsTheHookOf(mainCommit, hook);
    }

    public static IPreparation Prepare(string tree, string head, string mainCommit, string branch, string log)
    {
        Verdict taken = TreeCheck.TakeMain(
            tree,
            mainCommit,
            "merge",
            "-q",
            "--no-ff",
            "-m",
            $"Merge main into {branch}");
        if (taken is not Passed)
        {
            return new Settled(MarkNotPushed(taken));
        }

        string merged = ProgramRun.ReadOutput("git", "-C", tree, "rev-parse", "HEAD").Trim();
        if (string.Equals(merged, head, StringComparison.Ordinal))
        {
            return new Settled(CheckWithoutPush(tree, log));
        }

        return ProgramRun.Start("git", "cat-file", "-e", $"{merged}:{FileTheHookAsksFor}").ExitCode == 0
            ? new ReadyToPush(merged, branch, log)
            : new Settled(new Unknown(
                $"not pushed, without {FileTheHookAsksFor} the pre-push hook would not check it"));
    }

    // No force option: git refuses a branch that moved.
    public static Verdict Push(string commit, string branch, string log)
    {
        ProgramRun push = ProgramRun.Start(
            "git",
            "push",
            "--no-follow-tags",
            GitHub.Remote,
            $"{commit}:refs/heads/{branch}");
        if (push.ExitCode == 0)
        {
            return new Passed($"pushed {commit[..GitHub.ShortCommitLength]}");
        }

        string[] errorLines = push.Errors.ReplaceLineEndings("\n").Split('\n');
        string output = push.Output + push.Errors;
        if (IsRefused(errorLines, commit, "does not pass with origin/main merged"))
        {
            return new Failed(TreeCheck.WriteLog("not pushed, fails the check with main", output, log));
        }

        return IsRefused(errorLines, commit, "does not merge with origin/main")
            ? new Failed(TreeCheck.WriteLog("not pushed, conflicts with main", output, log))
            : new Unknown(TreeCheck.WriteLog("not pushed, the push was refused", output, log));
    }

    // The hook's line starts in the middle of another one when the check's last line has no end.
    private static bool IsRefused(string[] errorLines, string commit, string reason) =>
        Array.Exists(errorLines, line => line.EndsWith($"{HookRefusal}{commit} {reason}", StringComparison.Ordinal));

    private static bool IsExecutable(string path) =>
        OperatingSystem.IsWindows() || File.GetUnixFileMode(path).HasFlag(UnixFileMode.UserExecute);

    private static bool HoldsTheHookOf(string mainCommit, string hook)
    {
        string expected = ProgramRun.ReadOutput("git", "show", $"{mainCommit}:{HookInMain}");
        return string.Equals(
            File.ReadAllText(hook).ReplaceLineEndings("\n"),
            expected.ReplaceLineEndings("\n"),
            StringComparison.Ordinal);
    }

    private static Verdict CheckWithoutPush(string tree, string log)
    {
        Verdict check = TreeCheck.RunCheck(tree, log);
        return check is Passed ? new Passed("has main already, nothing pushed") : MarkNotPushed(check);
    }

    private static Verdict MarkNotPushed(Verdict verdict) => verdict is MergeRefused
        ? new Unknown($"not pushed, {verdict.Report}")
        : new Failed($"not pushed, {verdict.Report}");
}

internal interface IPreparation
{
    Verdict Finish();
}

internal sealed record Settled(Verdict Verdict) : IPreparation
{
    public Verdict Finish() => Verdict;
}

internal sealed record ReadyToPush(string Commit, string Branch, string Log) : IPreparation
{
    public Verdict Finish() => BranchUpdate.Push(Commit, Branch, Log);
}
