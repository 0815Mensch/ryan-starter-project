using System.Runtime.InteropServices;

namespace ModelBench.Machines;

public static class ThisMachine
{
    public static IMachine Create(IReadOnlyDictionary<string, string> environment)
    {
        string os = RuntimeInformation.OSDescription;
        if (OperatingSystem.IsLinux())
        {
            return new LinuxMachine("/", os, ProgramQuery.WithEnvironment(environment, ProgramQuery.UsualLimit));
        }

        return OperatingSystem.IsWindows() ? CreateWindows(os, environment) : new UnknownMachine();
    }

    private static WindowsMachine CreateWindows(string os, IReadOnlyDictionary<string, string> environment)
    {
        // A PowerShell 7 that started the runner leaves module paths that Windows PowerShell cannot load.
        Dictionary<string, string> passed = environment
            .Where(variable => !variable.Key.Equals("PSModulePath", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(StringComparer.OrdinalIgnoreCase);
        ReadProgram readProgram = ProgramQuery.WithEnvironment(passed, ProgramQuery.UsualLimit);
        string powerShell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        return new WindowsMachine(
            os,
            (_, arguments) => readProgram(powerShell, arguments),
            Environment.GetEnvironmentVariables);
    }
}
