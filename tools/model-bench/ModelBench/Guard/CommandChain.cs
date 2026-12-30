using System.Globalization;

namespace ModelBench.Guard;

public static class CommandChain
{
    private const string TimeoutOption = "--timeout";

    public static readonly IReadOnlyList<string> ReadingPrograms =
        ["ls", "cat", "grep", "head", "tail", "wc", "sha256sum"];

    public static ShellDecision Judge(string command, ShellScope scope, string currentFolder)
    {
        ShellToken[] tokens = [.. ShellTokens.Split(command).Where(token => token.Kind != TokenKind.Redirect)];
        string folder = currentFolder;
        foreach (ShellToken[] step in SplitAt(tokens, TokenKind.And))
        {
            ShellDecision decision;
            if (step is [{ Kind: TokenKind.Word, Text: "cd" }, { Kind: TokenKind.Word, Text: not ['-', ..] } target])
            {
                folder = ShellPath.ResolveFullPath(target.Text, folder);
                decision = CanEnter(folder, scope) ? new Allowed() : RefuseUnlisted(scope);
            }
            else
            {
                decision = JudgePipeline(step, new ShellPlace(scope, folder));
            }

            if (decision is Refused)
            {
                return decision;
            }
        }

        return new Allowed();
    }

    private static bool CanEnter(string folder, ShellScope scope) =>
        scope.CanBuild
            ? ShellPath.IsInside(folder, scope.WorkFolder)
            : ShellPath.AreSame(folder, scope.Copy, scope.Copy);

    private static ShellDecision JudgePipeline(ShellToken[] step, ShellPlace place)
    {
        ShellToken[][] programs = [.. SplitAt(step, TokenKind.Pipe)];
        bool areReadable = Array.TrueForAll(programs, IsProgram);
        return areReadable && programs.Skip(1).All(program => IsReading(ReadWords(program)))
            ? JudgeProgram(ReadWords(programs[0]), place)
            : RefuseUnlisted(place.Scope);
    }

    private static bool IsProgram(ShellToken[] tokens) =>
        tokens.Length > 0 && Array.TrueForAll(tokens, token => token.Kind == TokenKind.Word);

    private static string[] ReadWords(ShellToken[] program) => [.. program.Select(token => token.Text)];

    private static ShellDecision JudgeProgram(string[] words, ShellPlace place) => words switch
    {
        _ when IsReading(words) => new Allowed(),
        ["git", .. string[] arguments] => JudgeGit(arguments, place),
        _ when !place.Scope.CanBuild => RefuseUnlisted(place.Scope),
        ["dotnet", "run", string script, "--", .. string[] job]
            when ShellPath.AreSame(script, StartScripts.WaitJobFile, place.Folder) => JudgeWaitJob(job, place),
        ["dotnet", .. string[] arguments]
            when DotnetArguments.AreAllowed(arguments, path => WritablePaths.IsAtOrBelowRoot(path, place)) =>
            new Allowed(),
        ["sh" or "bash", string script] when ShellPath.AreSame(script, StartScripts.CheckFile, place.Folder) =>
            StartScripts.JudgeCheck(place.Scope, place.Folder),
        [string program, .. string[] arguments] when FileCommands.AreAllowed(program, arguments, place) =>
            new Allowed(),
        _ => RefuseUnlisted(place.Scope),
    };

    private static bool IsReading(string[] words) => words[0] switch
    {
        "tail" => !words.Skip(1).Any(WaitsForMore),
        "grep" => !words.Skip(1).Any(HasPatternFile),
        "wc" => !words.Skip(1).Any(HasFileList),
        "sha256sum" => !words.Skip(1).Any(word => word.StartsWith('-')),
        string program => ReadingPrograms.Contains(program),
    };

    private static bool HasPatternFile(string option) =>
        option.StartsWith("--exclude-f", StringComparison.Ordinal)
        || (option is ['-', not '-', ..] && option.Contains('f'));

    private static bool HasFileList(string option) => option.StartsWith("--f", StringComparison.Ordinal);

    private static bool WaitsForMore(string option) =>
        option.StartsWith("--f", StringComparison.Ordinal)
        || (option is ['-', not '-', ..] && option.Contains('f', StringComparison.OrdinalIgnoreCase));

    private static ShellDecision JudgeGit(string[] arguments, ShellPlace place)
    {
        if (!GitArguments.AreAllowed(arguments, place))
        {
            return RefuseUnlisted(place.Scope);
        }

        return arguments[0] == "push"
            ? StartScripts.JudgeCheck(place.Scope, place.Scope.Copy)
            : new Allowed();
    }

    private static ShellDecision JudgeWaitJob(string[] arguments, ShellPlace place)
    {
        string[] job = arguments is [TimeoutOption, string minutes, .. string[] rest] && IsNumber(minutes)
            ? rest
            : arguments;
        bool isWaitingForItself = job is [] or ["dotnet", "run", ..];
        ShellDecision decision = isWaitingForItself ? RefuseUnlisted(place.Scope) : JudgeProgram(job, place);
        return decision is Refused ? decision : StartScripts.JudgeTools(place.Scope, place.Folder);
    }

    private static bool IsNumber(string text) =>
        double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _);

    private static IEnumerable<ShellToken[]> SplitAt(ShellToken[] tokens, TokenKind separator)
    {
        int start = 0;
        while (Array.FindIndex(tokens, start, token => token.Kind == separator) is int end and >= 0)
        {
            yield return tokens[start..end];
            start = end + 1;
        }

        yield return tokens[start..];
    }

    private static Refused RefuseUnlisted(ShellScope scope) => new Refused(
        scope.CanBuild
            ? $"""
              This shell runs only these commands. Several may be joined with &&:
              - cd, inside {scope.WorkFolder}
              - {string.Join(", ", ReadingPrograms)}, also after a |
              - mkdir, cp, mv, rm, in {scope.Copy} and its temporary folder ../tmp
              - git {string.Join(", ", GitArguments.CommandNames)}, with their usual options.
                Clones go from ../origin.git to ../tmp, pushes to origin. Quote a name such as "HEAD~1"
              - dotnet build, dotnet test or dotnet restore
              - sh {StartScripts.CheckFile}
              - dotnet run {StartScripts.WaitJobFile} -- <one of these commands>
              There is no variable, no $(...), no ;, no redirect but to /dev/null, and a text stays on one line:
              give a longer commit message with several -m.
              Nothing is changed in .git, .claude, {StartScripts.HooksFolder} or the root's tools/.
              """
            : $"""
              This shell only reads: {string.Join(", ", ReadingPrograms)}, and git
              {string.Join(", ", GitArguments.ReadingCommandNames)}, in {scope.Copy}.
              """);
}

public sealed record ShellPlace(ShellScope Scope, string Folder);
