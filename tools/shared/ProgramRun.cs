using System.Diagnostics;

namespace Tools;

internal sealed record ProgramRun(int ExitCode, string Output, string Errors)
{
    public string FirstErrorLine => Errors.Trim().Split('\n')[0].Trim();

    public static ProgramRun Start(ProcessStartInfo start, string input = "")
    {
        start.RedirectStandardInput = true;
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        using Process process = Process.Start(start)
            ?? throw new InvalidOperationException($"{start.FileName} did not start.");
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> errors = process.StandardError.ReadToEndAsync();
        Send(process.StandardInput, input);
        process.WaitForExit();
        return new ProgramRun(process.ExitCode, output.GetAwaiter().GetResult(), errors.GetAwaiter().GetResult());
    }

    public static ProgramRun Start(string program, params string[] arguments) =>
        Start(new ProcessStartInfo(program, arguments));

    public static string ReadOutput(string program, params string[] arguments)
    {
        ProgramRun run = Start(program, arguments);
        return run.ExitCode == 0
            ? run.Output
            : throw new InvalidOperationException($"{program} failed: {run.FirstErrorLine}");
    }

    private static void Send(StreamWriter standardInput, string input)
    {
        try
        {
            using (standardInput)
            {
                standardInput.Write(input);
            }
        }
        catch (IOException)
        {
            // The program stopped reading: its exit code and errors say why.
        }
    }
}
