using System.Diagnostics;

// Windows starts only programs: a copy of this one runs the script that the file beside it names.
string program = Environment.ProcessPath ?? throw new InvalidOperationException("The launcher has no path.");
string[] shellAndScript = await File.ReadAllLinesAsync(Path.ChangeExtension(program, ".launch"));
string shell = shellAndScript[0];
ProcessStartInfo start = new ProcessStartInfo(shell, [.. shellAndScript[1..], .. args]);

// The shell of Git finds cat, sleep and its other tools only when its own folder is on the PATH.
start.Environment["PATH"] =
    $"{Path.GetDirectoryName(shell)}{Path.PathSeparator}{Environment.GetEnvironmentVariable("PATH")}";

// Without this the shell of Git takes a * in an argument from a program of Windows for file names.
start.Environment["MSYS"] = "noglob";
using Process script = Process.Start(start) ?? throw new InvalidOperationException($"{shell} did not start.");
await script.WaitForExitAsync();
return script.ExitCode;
