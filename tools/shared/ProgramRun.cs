using System.Diagnostics;

namespace Tools;

internal sealed record ProgramRun(int ExitCode, string Output, string Errors)
{
    public string FirstErrorLine => Errors.Trim().Split('\n')[0].Trim();

    public static ProgramRun Start(ProcessStartInfo start)
    {
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        using Process process = Process.Start(start)
            ?? throw new InvalidOperationException($"{start.FileName} did not start.");
        if (start.RedirectStandardInput)
        {
            process.StandardInput.Close();
        }

        Task<string> errors = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return new ProgramRun(process.ExitCode, output, errors.GetAwaiter().GetResult());
    }

    public static ProgramRun Start(string program, params string[] arguments) =>
        Start(new ProcessStartInfo(program, arguments) { RedirectStandardInput = true });

    public static string ReadOutput(string program, params string[] arguments)
    {
        ProgramRun run = Start(program, arguments);
        return run.ExitCode == 0
            ? run.Output
            : throw new InvalidOperationException($"{program} failed: {run.FirstErrorLine}");
    }
}
