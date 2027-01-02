using System.Diagnostics;
using System.Globalization;

// Windows starts only programs: a copy of this one runs the script that the file beside it names.
string program = Environment.ProcessPath ?? throw new InvalidOperationException("The launcher has no path.");
string[] shellAndScript = await File.ReadAllLinesAsync(Path.ChangeExtension(program, ".launch"));
string shell = shellAndScript[0];
ProcessStartInfo start = new ProcessStartInfo(shell, shellAndScript[1..]);

// The shell of Git misreads a " on a command line from a program of Windows, so the arguments go by the environment.
start.Environment["MOCK_ARGUMENT_COUNT"] = args.Length.ToString(CultureInfo.InvariantCulture);
for (int index = 0; index < args.Length; index++)
{
    start.Environment[string.Create(CultureInfo.InvariantCulture, $"MOCK_ARGUMENT_{index}")] = args[index];
}

// The shell of Git finds cat, sleep and its other tools only when its own folder is on the PATH.
start.Environment["PATH"] =
    $"{Path.GetDirectoryName(shell)}{Path.PathSeparator}{Environment.GetEnvironmentVariable("PATH")}";
using Process script = Process.Start(start) ?? throw new InvalidOperationException($"{shell} did not start.");
await script.WaitForExitAsync();
return script.ExitCode;
