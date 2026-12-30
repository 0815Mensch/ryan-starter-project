using System.Text.RegularExpressions;

namespace ModelBench.Guard;

public static partial class DotnetArguments
{
    private const string ParentFolder = "..";

    private static readonly string[] Commands = ["build", "test", "restore"];

    private static readonly string[] Switches = ["--no-restore", "--no-build", "--nologo", "-nologo"];

    private static readonly Dictionary<string, OptionValue> Options =
        new Dictionary<string, OptionValue>(StringComparer.Ordinal)
        {
            ["-c"] = OptionValue.Configuration,
            ["--configuration"] = OptionValue.Configuration,
            ["-v"] = OptionValue.Verbosity,
            ["--verbosity"] = OptionValue.Verbosity,
            ["--project"] = OptionValue.ProjectPath,
            ["--solution"] = OptionValue.ProjectPath,
            ["--filter-class"] = OptionValue.TestFilter,
            ["--filter-method"] = OptionValue.TestFilter,
        };

    private static readonly string[] Configurations = ["Debug", "Release"];

    private static readonly string[] Verbosities =
        ["q", "quiet", "m", "minimal", "n", "normal", "d", "detailed", "diag", "diagnostic"];

    private enum OptionValue
    {
        Configuration,
        Verbosity,
        ProjectPath,
        TestFilter,
    }

    public static bool AreAllowed(string[] words, Func<string, bool> isOpenPath) =>
        words is [string command, .. string[] arguments]
        && Commands.Contains(command)
        && AreAllowedAfterCommand(arguments, isOpenPath);

    private static bool AreAllowedAfterCommand(string[] arguments, Func<string, bool> isOpenPath)
    {
        Queue<string> left = new Queue<string>(arguments.SelectMany(SplitValue));
        while (left.TryDequeue(out string? word))
        {
            bool isAllowed = Options.TryGetValue(word, out OptionValue kind)
                ? left.TryDequeue(out string? value) && IsAllowed(value, kind, isOpenPath)
                : Switches.Contains(word) || IsAllowed(word, OptionValue.ProjectPath, isOpenPath);
            if (!isAllowed)
            {
                return false;
            }
        }

        return true;
    }

    private static IEnumerable<string> SplitValue(string word)
    {
        Match match = OptionWithValue().Match(word);
        string option = match.Groups["option"].Value;
        return Options.ContainsKey(option) ? [option, match.Groups["value"].Value] : [word];
    }

    private static bool IsAllowed(string value, OptionValue kind, Func<string, bool> isOpenPath)
    {
        bool isOptionOrResponseFile = value is "" or ['-' or '@', ..];
        return !isOptionOrResponseFile && kind switch
        {
            OptionValue.Configuration => Configurations.Contains(value),
            OptionValue.Verbosity => Verbosities.Contains(value),
            OptionValue.ProjectPath => !value.Contains(ParentFolder, StringComparison.Ordinal)
                && isOpenPath(value),
            _ => TestNames().IsMatch(value),
        };
    }

    [GeneratedRegex(@"\A(?<option>--?[a-z-]+)[=:](?<value>.*)\z", RegexOptions.ExplicitCapture)]
    private static partial Regex OptionWithValue();

    [GeneratedRegex(@"\A[\w.*+]+\z")]
    private static partial Regex TestNames();
}
