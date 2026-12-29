using System.Diagnostics;
using System.Runtime.Versioning;

namespace ModelBench.Tests;

internal static class TestFile
{
    private const string WriteAndMakeExecutable = """printf %s "$1" > "$0" && chmod 700 "$0" """;

    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.Combine(path, ".."));
        File.WriteAllText(path, text);
    }

    [UnsupportedOSPlatform("windows")]
    public static void WriteProgram(string path, string text)
    {
        Directory.CreateDirectory(Path.Combine(path, ".."));

        // If this process opened the file, a program that another test is starting would keep it open for a moment,
        // and Linux refuses to start a file that is open for writing.
        using Process shell = Process.Start("/bin/sh", ["-c", WriteAndMakeExecutable, path, text]);
        shell.WaitForExit();
        if (shell.ExitCode != 0)
        {
            throw new InvalidOperationException($"{path} was not written.");
        }
    }
}
