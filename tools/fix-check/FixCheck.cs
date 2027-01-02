#:property PublishAot=false
#:property RestoreLockedMode=true
#:property UsesSharedTools=true
#:property SharedHash=0eaa0a47e702
#:property ToolHash=83c84a249a60
using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Tools;

internal static class FixCheck
{
    private const string Usage = "Usage: dotnet run tools/fix-check/FixCheck.cs -- <reviewed commit> <review file>...";

    public static int Main(string[] arguments)
    {
        if (arguments is not [string reviewed, _, ..])
        {
            Console.Error.WriteLine(Usage);
            return 1;
        }

        if (Check(reviewed, arguments[1..]) is FixVerdict.Refused refused)
        {
            Console.WriteLine($"not word for word: {refused.Reason}");
            return 1;
        }

        Console.WriteLine("word for word");
        return 0;
    }

    private static FixVerdict Check(string reviewed, string[] reviewFiles)
    {
        try
        {
            string[] reviews = reviewFiles.Select(File.ReadAllText).ToArray();
            return WordForWord.Check(RunGit, from: reviewed, to: "HEAD", reviews);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or Win32Exception)
        {
            return new FixVerdict.Refused(problem.Message);
        }
    }

    private static string RunGit(string input, params string[] arguments)
    {
        ProcessStartInfo start = new ProcessStartInfo("git", arguments)
        {
            StandardInputEncoding = new UTF8Encoding(),
            StandardOutputEncoding = Encoding.UTF8,
        };
        ProgramRun run = ProgramRun.Start(start, input);
        return run.ExitCode == 0
            ? run.Output
            : throw new InvalidOperationException($"git {arguments[0]} failed: {run.FirstErrorLine}");
    }
}
