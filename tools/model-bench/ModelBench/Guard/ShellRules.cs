using System.Text.RegularExpressions;
using ModelBench.Sessions;

namespace ModelBench.Guard;

public static partial class ShellRules
{
    private const string UnquotedStar =
        "An unquoted * is a reason for this refusal. Quote it, such as '*Fee*', or write the names out.";

    public static ShellDecision Judge(string command, ShellScope scope) =>
        Judge(command, scope, currentFolder: scope.Copy);

    public static ShellDecision Judge(string command, ShellScope scope, string currentFolder)
    {
        ShellDecision decision = JudgeByScope(command, scope, currentFolder);
        return decision is Refused refused && ShellTokens.HasUnquotedStar(command)
            ? new Refused($"{refused.Why}\n{UnquotedStar}")
            : decision;
    }

    private static ShellDecision JudgeByScope(string command, ShellScope scope, string currentFolder) => scope switch
    {
        { Wrapper.IsSandbox: true } => new Allowed(),
        { Skills: SkillSet.None, CanBuild: true } => JudgeByList(command, scope),
        _ => CommandChain.Judge(command, scope, currentFolder),
    };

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
        return isOneProgram && CutsOutputOnly().IsMatch(filters)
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
        ["dotnet", .. string[] arguments]
            when DotnetArguments.AreAllowed(arguments, path => ShellPath.IsInside(path, scope.Copy)) =>
            new Allowed(),
        ["sh" or "bash", string script] when ShellPath.AreSame(script, StartScripts.CheckFile, scope.Copy) =>
            StartScripts.JudgeCheck(scope, scope.Copy),
        _ => RefuseUnlisted(scope),
    };

    private static Refused RefuseUnlisted(ShellScope scope) => new Refused(
        $"""
         This shell runs only these commands, one per call:
         - dotnet build, dotnet test or dotnet restore, with a project of this folder,
           -c, -v, --no-restore, --no-build, --filter-class or --filter-method
         - sh {StartScripts.CheckFile}
         Before it may stand: cd "{scope.Copy}" &&. After it: 2>&1, 2>/dev/null, | head -n 20 or | tail -n 20.
         Read, search and change files with your file tools.
         """);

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
