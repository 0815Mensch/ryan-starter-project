namespace ModelBench.Tests;

internal static class LaunchedScript
{
    private const string Launcher = "ScriptLauncher";

    private const string RunWithArguments =
        """
        script=$1
        arguments=()
        for ((index = 0; index < MOCK_ARGUMENT_COUNT; index++)); do
          name=MOCK_ARGUMENT_$index
          arguments+=("${!name}")
          unset "$name"
        done
        set -- "${arguments[@]}"
        BASH_ARGV0=$script
        unset MOCK_ARGUMENT_COUNT script arguments index name
        source "$0"
        """;

    private static readonly string[] FilesBesideTheLauncher = [".dll", ".runtimeconfig.json", ".deps.json"];

    public static string Write(string path, string text)
    {
        string program = Path.ChangeExtension(path, ".exe");
        string script = program == path ? Path.ChangeExtension(path, ".script") : path;
        string runner = Path.ChangeExtension(program, ".runner");
        TestFile.Write(script, text);
        TestFile.Write(runner, RunWithArguments);
        CopyLauncher(program);
        File.WriteAllLines(
            Path.ChangeExtension(program, ".launch"),
            [GitBash.Program, ForShell(runner), ForShell(script)]);
        return program;
    }

    private static string ForShell(string path) => path.Replace('\\', '/');

    private static void CopyLauncher(string program)
    {
        string built = Path.Combine(AppContext.BaseDirectory, Launcher);
        string suffix = OperatingSystem.IsWindows() ? ".exe" : "";
        CopyUnlessThere(built + suffix, program);
        foreach (string part in FilesBesideTheLauncher)
        {
            CopyUnlessThere(built + part, Path.GetFullPath(Path.Combine(program, "..", Launcher + part)));
        }
    }

    // Windows refuses to write over a file of a program that is running.
    private static void CopyUnlessThere(string source, string target)
    {
        if (!File.Exists(target))
        {
            TestFile.CopyProgram(source, target);
        }
    }
}
