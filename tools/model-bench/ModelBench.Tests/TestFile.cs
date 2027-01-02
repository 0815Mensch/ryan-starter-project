using System.Diagnostics;

namespace ModelBench.Tests;

internal static class TestFile
{
    private const string WriteAndMakeExecutable = """printf %s "$1" > "$0" && chmod 700 "$0" """;

    private const string CopyWithItsRights = """cp "$1" "$0" """;

    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.Combine(path, ".."));
        File.WriteAllText(path, text);
    }

    // On Windows the program that starts the script stands beside it, with the ending .exe.
    public static void WriteProgram(string path, string text)
    {
        if (OperatingSystem.IsWindows())
        {
            LaunchedScript.Write(path, text);
        }
        else
        {
            RunShell(WriteAndMakeExecutable, path, text);
        }
    }

    public static void CopyProgram(string source, string target)
    {
        if (OperatingSystem.IsWindows())
        {
            File.Copy(source, target);
        }
        else
        {
            RunShell(CopyWithItsRights, target, source);
        }
    }

    // A file this process itself wrote cannot be started while a process it just forked still holds it open.
    private static void RunShell(string script, string written, string argument)
    {
        Directory.CreateDirectory(Path.Combine(written, ".."));
        using Process shell = Process.Start("/bin/sh", ["-c", script, written, argument]);
        shell.WaitForExit();
        if (shell.ExitCode != 0)
        {
            throw new InvalidOperationException($"{written} was not written.");
        }
    }
}
