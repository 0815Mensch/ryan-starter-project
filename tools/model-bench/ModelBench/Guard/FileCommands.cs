namespace ModelBench.Guard;

public static class FileCommands
{
    private static readonly Dictionary<string, FileCommand> Commands =
        new Dictionary<string, FileCommand>(StringComparer.Ordinal)
        {
            ["mkdir"] = new FileCommand(Letters: "pv", Words: ["--parents"], AreAllAllowed),
            ["rm"] = new FileCommand(Letters: "rRfv", Words: ["--recursive", "--force"], AreAllAllowed),
            ["cp"] = new FileCommand(Letters: "rRafpnv", Words: ["--recursive", "--force"], CanCopy),
            ["mv"] = new FileCommand(Letters: "fnv", Words: ["--force"], CanMove),
        };

    public static bool AreAllowed(string program, string[] arguments, ShellPlace place)
    {
        if (!Commands.TryGetValue(program, out FileCommand? command))
        {
            return false;
        }

        string[] options = [.. arguments.Where(argument => argument.StartsWith('-'))];
        string[] paths = [.. arguments.Except(options)];
        return Array.TrueForAll(options, command.Allows) && command.AcceptsPaths(paths, place);
    }

    private static bool AreAllAllowed(string[] paths, ShellPlace place) =>
        paths.Length > 0 && Array.TrueForAll(paths, path => WritablePaths.CanChange(path, place));

    private static bool CanMove(string[] paths, ShellPlace place) =>
        AreAllAllowed(paths[..^Math.Min(1, paths.Length)], place) && CanCopy(paths, place);

    private static bool CanCopy(string[] paths, ShellPlace place)
    {
        if (paths is not [.. string[] sources, string target] || sources.Length == 0)
        {
            return false;
        }

        // The target may be a folder or a new name, so what would be written in both cases has to be allowed.
        string[] names = [.. sources.Select(source => Path.GetFileName(Path.TrimEndingDirectorySeparator(source)))];
        return Array.TrueForAll(names, name => name is not ("" or "." or ".."))
            && (WritablePaths.CanChange(target, place) || WritablePaths.IsRoot(target, place))
            && Array.TrueForAll(names, name => WritablePaths.CanChange(Path.Combine(target, name), place));
    }

    private sealed record FileCommand(string Letters, string[] Words, Func<string[], ShellPlace, bool> AcceptsPaths)
    {
        public bool Allows(string option) =>
            Words.Contains(option)
            || (option.Length > 1 && !option.StartsWith("--", StringComparison.Ordinal)
                && option.Skip(1).All(Letters.Contains));
    }
}
