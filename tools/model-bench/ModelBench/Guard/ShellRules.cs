using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Guard;

public static partial class ShellRules
{
    private const string CheckFile = ".githooks/check";

    private static readonly Dictionary<string, string> TrustedGitOnly =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["GIT_CONFIG_NOSYSTEM"] = "1",
            ["GIT_NO_REPLACE_OBJECTS"] = "1",
        };

    public static ShellDecision Judge(string command, ShellScope scope) =>
        scope.Wrapper.IsSandbox ? new Allowed() : JudgeByList(command, scope);

    private static ShellDecision JudgeByList(string command, ShellScope scope)
    {
        IReadOnlyList<ShellToken> tokens = ShellTokens.Split(command);
        ShellToken[] steps = [.. tokens.Where(token => token.Kind != TokenKind.Redirect)];
        return steps switch
        {
            [] => RefuseUnlisted(scope),
            [{ Kind: TokenKind.Word, Text: "cd" }, { Kind: TokenKind.Word } folder, .. ShellToken[] rest]
                when ShellPath.AreSame(folder.Text, scope.Copy, scope.Copy) => JudgeAfterFolder(rest, scope),
            _ => JudgePipeline(steps, scope),
        };
    }

    private static ShellDecision JudgeAfterFolder(ShellToken[] steps, ShellScope scope) => steps switch
    {
        [] => new Allowed(),
        [{ Kind: TokenKind.And }, .. ShellToken[] rest] => JudgePipeline(rest, scope),
        _ => RefuseUnlisted(scope),
    };

    private static ShellDecision JudgePipeline(ShellToken[] steps, ShellScope scope)
    {
        ShellToken[] program = [.. steps.TakeWhile(step => step.Kind != TokenKind.Pipe)];
        string filters = string.Join(' ', steps.Skip(program.Length).Select(DescribeFilterPart));
        bool isOneProgram = Array.TrueForAll(program, step => step.Kind == TokenKind.Word);
        return isOneProgram && CutsOutputOnly().IsMatch(filters) && scope.CanBuild
            ? JudgeProgram([.. program.Select(step => step.Text)], scope)
            : RefuseUnlisted(scope);
    }

    private static string DescribeFilterPart(ShellToken step) => step.Kind switch
    {
        TokenKind.Pipe => "|",
        TokenKind.Word => step.Text,
        _ => "?",
    };

    private static ShellDecision JudgeProgram(string[] words, ShellScope scope) => words switch
    {
        ["dotnet", .. string[] arguments] when DotnetArguments.AreAllowed(arguments, scope.Copy) => new Allowed(),
        ["sh" or "bash", string script] when ShellPath.AreSame(script, CheckFile, scope.Copy) => JudgeCheck(scope),
        _ => RefuseUnlisted(scope),
    };

    private static ShellDecision JudgeCheck(ShellScope scope)
    {
        string script = Path.Combine(scope.Copy, CheckFile);
        return File.Exists(script) && HashNow(script, scope) == HashAtStart(scope)
            ? new Allowed()
            : new Refused($"{CheckFile} was changed, so it may not run. Put its first text back.");
    }

    private static string HashNow(string script, ShellScope scope) =>
        Git.Run(scope.Copy, TrustedGitOnly, "hash-object", "--no-filters", "--", script);

    private static string HashAtStart(ShellScope scope) =>
        Git.Run(scope.Copy, TrustedGitOnly, "rev-parse", "--verify", $"{scope.StartTree}:{CheckFile}");

    private static Refused RefuseUnlisted(ShellScope scope) => new Refused(
        scope.CanBuild
            ? $"""
              This shell runs only these commands, one per call:
              - dotnet build, dotnet test or dotnet restore, with a project of this folder,
                -c, -v, --no-restore, --no-build, --filter-class or --filter-method
              - sh {CheckFile}
              Before it may stand: cd "{scope.Copy}" &&. After it: 2>&1, 2>/dev/null, | head -n 20 or | tail -n 20.
              Read, search and change files with your file tools.
              """
            : "This shell runs no command. Read and search files with your file tools.");

    [GeneratedRegex(@"\A(\| (head|tail)( -n ?\d+| -\d+)?( (?=\|)|\z))*\z", RegexOptions.ExplicitCapture)]
    private static partial Regex CutsOutputOnly();
}

public sealed record ShellScope(
    string Copy,
    string WorkFolder,
    SkillSet Skills,
    string StartTree,
    bool CanBuild,
    ShellWrapper Wrapper);

public abstract record ShellDecision(string Permission, string Why);

public sealed record Allowed() : ShellDecision(Permission: "allow", Why: "This command may run.");

public sealed record Refused(string Why) : ShellDecision(Permission: "deny", Why);
