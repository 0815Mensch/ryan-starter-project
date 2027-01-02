namespace ModelBench.Tests;

internal static class LaunchedScript
{
    private const string Launcher = "ScriptLauncher";

    private static readonly string[] FilesBesideTheLauncher = [".dll", ".runtimeconfig.json", ".deps.json"];

    public static string Write(string path, string text)
    {
        string program = Path.ChangeExtension(path, ".exe");
        string script = program == path ? Path.ChangeExtension(path, ".script") : path;
        TestFile.Write(script, text);
        CopyLauncher(program);
        File.WriteAllLines(Path.ChangeExtension(program, ".launch"), [GitBash.Program, script.Replace('\\', '/')]);
        return program;
    }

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
