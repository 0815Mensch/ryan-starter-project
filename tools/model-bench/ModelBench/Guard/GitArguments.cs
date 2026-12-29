using System.Text.RegularExpressions;

namespace ModelBench.Guard;

public static partial class GitArguments
{
    private const string OriginName = "origin";

    private static readonly string[] DiffSwitches =
    [
        "-p", "--patch", "--no-patch", "-s", "-w", "--stat", "--shortstat", "--numstat", "--summary",
        "--name-only", "--name-status", "--check", "--no-color", "--no-renames", "-M",
    ];

    private static readonly string[] LogSwitches =
    [
        .. DiffSwitches, "--oneline", "--pretty", "--graph", "--all", "--decorate", "--reverse",
        "--first-parent", "--no-merges",
    ];

    private static readonly Dictionary<string, GitCommand> Reading =
        new Dictionary<string, GitCommand>(StringComparer.Ordinal)
        {
            ["status"] = new GitCommand(
                ["-s", "--short", "--porcelain", "-b", "--branch", "-uno", "-uall", "--ignored"],
                Valued: [],
                AcceptAny),
            ["diff"] = new GitCommand([.. DiffSwitches, "--cached", "--staged"], ["--unified="], AcceptAny),
            ["log"] = new GitCommand(
                LogSwitches,
                ["-n", "--max-count", "--grep", "--format=", "--pretty=", "--unified="],
                AcceptAny),
            ["show"] = new GitCommand(
                [.. DiffSwitches, "--oneline", "--pretty"],
                ["--format=", "--pretty=", "--unified="],
                AcceptAny),
        };

    private static readonly Dictionary<string, GitCommand> Changing =
        new Dictionary<string, GitCommand>(StringComparer.Ordinal)
        {
            ["add"] = new GitCommand(["-A", "--all", "-u", "--update", "-v", "-N"], Valued: [], AcceptAny),
            ["commit"] = new GitCommand(
                ["-a", "--all", "--amend", "--no-edit", "--allow-empty", "-q", "--quiet", "-v"],
                ["-m", "--message"],
                AcceptAny),
            ["switch"] = new GitCommand(["-q", "--quiet", "--detach"], ["-c", "--create"], AcceptAny),
            ["branch"] = new GitCommand(
                ["-a", "--all", "-r", "--list", "-v", "-vv", "--show-current", "-d", "-D", "-m", "-M"],
                Valued: [],
                AcceptAny),
            ["merge"] = new GitCommand(
                ["--no-edit", "--ff-only", "--no-ff", "--abort", "-q", "--quiet"],
                ["-m"],
                AcceptAny),
            ["rev-parse"] = new GitCommand(
                ["--abbrev-ref", "--short", "--verify", "--show-toplevel", "-q"],
                Valued: [],
                AcceptAny),
            ["remote"] = new GitCommand(["-v"], Valued: [], AreRemoteRead),
            ["fetch"] = new GitCommand(["-q", "--quiet", "-p", "--prune"], Valued: [], AreOnlyOrigin),
            ["push"] = new GitCommand(["-q", "--quiet", "-u", "--set-upstream"], Valued: [], AreOnlyOrigin),
            ["clone"] = new GitCommand(
                ["-q", "--quiet", "--single-branch"],
                ["-b", "--branch", "--depth"],
                AreLocalClone),
            ["worktree"] = new GitCommand(["--detach", "-f", "--force"], ["-b"], AreWorktreeInside),
        };

    public static IEnumerable<string> ReadingCommandNames => Reading.Keys;

    public static IEnumerable<string> CommandNames => Reading.Keys.Concat(Changing.Keys);

    public static bool AreAllowed(string[] words, ShellPlace place)
    {
        if (words is not [string name, .. string[] arguments])
        {
            return false;
        }

        bool canChange = place.Scope.CanBuild;

        bool isTrustedRepository = canChange || ShellPath.AreSame(place.Folder, place.Scope.Copy, place.Folder);
        bool isListed = Reading.TryGetValue(name, out GitCommand? command)
            || (canChange && Changing.TryGetValue(name, out command));
        return isTrustedRepository && isListed && command is not null && AreAllowed(arguments, command, place);
    }

    private static bool AreAllowed(string[] arguments, GitCommand command, ShellPlace place)
    {
        string[] options = [.. arguments.TakeWhile(argument => argument != "--")];
        List<string> operands = [];
        Queue<string> left = new Queue<string>(options);
        while (left.TryDequeue(out string? word))
        {
            if (word is "-" or not ['-', ..])
            {
                operands.Add(word);
                continue;
            }

            bool isAllowed = command.ClassifyOption(word) switch
            {
                GitOption.Complete => true,
                GitOption.NeedsValue => left.TryDequeue(out string? value) && !value.StartsWith('-'),
                _ => false,
            };
            if (!isAllowed)
            {
                return false;
            }
        }

        return command.AcceptsOperands([.. operands, .. arguments.Skip(options.Length + 1)], place);
    }

    private static bool AcceptAny(string[] operands, ShellPlace place) => true;

    private static bool AreRemoteRead(string[] operands, ShellPlace place) =>
        operands is [] or ["get-url", OriginName];

    private static bool AreOnlyOrigin(string[] operands, ShellPlace place) =>
        operands is [] || (operands is [OriginName, .. string[] refs] && Array.TrueForAll(refs, RefSpec().IsMatch));

    private static bool AreLocalClone(string[] operands, ShellPlace place) =>
        operands is [string source, string target]
        && IsLocalRepository(source, place)
        && WritablePaths.IsInTemporaryFolder(target, place);

    private static bool IsLocalRepository(string source, ShellPlace place)
    {
        string path = ShellPath.ResolveFullPath(source, place.Folder);
        return !RemoteMark().IsMatch(source)
            && ShellPath.IsInside(path, place.Scope.WorkFolder)
            && Directory.Exists(path);
    }

    private static bool AreWorktreeInside(string[] operands, ShellPlace place) => operands switch
    {
        ["list" or "prune"] => true,
        ["add" or "remove", string path] => WritablePaths.CanChange(path, place),
        ["add", string path, _] => WritablePaths.CanChange(path, place),
        _ => false,
    };

    [GeneratedRegex(@"\A[\w./-]+(:[\w./-]+)?\z")]
    private static partial Regex RefSpec();

    // On Windows C:\ is a folder, not a computer named C.
    [GeneratedRegex(@"\A(?![A-Za-z]:[/\\]).*:|\A[/\\]{2}")]
    private static partial Regex RemoteMark();

    private enum GitOption
    {
        Refused,
        Complete,
        NeedsValue,
    }

    private sealed partial record GitCommand(
        string[] Switches,
        string[] Valued,
        Func<string[], ShellPlace, bool> AcceptsOperands)
    {
        public GitOption ClassifyOption(string word) => word switch
        {
            _ when Switches.Contains(word) => GitOption.Complete,
            _ when Valued.Contains(word) => GitOption.NeedsValue,
            _ when HasListedValue(word) => GitOption.Complete,
            _ when CountOption().IsMatch(word) && ReadsHistory => GitOption.Complete,
            _ when JoinedLetters().IsMatch(word) => ClassifyLetters(word),
            _ => GitOption.Refused,
        };

        private bool ReadsHistory => Valued.Contains("--unified=");

        private bool HasListedValue(string word)
        {
            string name = NameBeforeValue().Match(word).Value;
            return Valued.Contains(name) || Valued.Contains(name + "=");
        }

        private GitOption ClassifyLetters(string word) =>
            word[1..^1].All(letter => Switches.Contains($"-{letter}"))
                ? ClassifyOption($"-{word[^1]}")
                : GitOption.Refused;

        [GeneratedRegex(@"\A--[a-z-]+(?==)")]
        private static partial Regex NameBeforeValue();

        [GeneratedRegex(@"\A-[nU]?\d+\z")]
        private static partial Regex CountOption();

        [GeneratedRegex(@"\A-[A-Za-z]{2,}\z")]
        private static partial Regex JoinedLetters();
    }
}
