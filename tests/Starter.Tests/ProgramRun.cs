using System.Diagnostics;

namespace Starter.Tests;

internal sealed record ProgramRun(int ExitCode, string Output, string Errors)
{
    public static ProcessStartInfo PrepareScript(string script, string folder, params string[] arguments)
    {
        string path = Path.Combine(Repository.FindRoot(), "tools", script);
        return new ProcessStartInfo("dotnet", ["run", path, "--", .. arguments]) { WorkingDirectory = folder };
    }

    public static ProgramRun Start(ProcessStartInfo start)
    {
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        using Process process = Process.Start(start)
            ?? throw new InvalidOperationException($"{start.FileName} did not start.");
        Task<string> errors = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return new ProgramRun(process.ExitCode, output, errors.GetAwaiter().GetResult());
    }
}
