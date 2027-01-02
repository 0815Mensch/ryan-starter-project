using System.Collections;
using ModelBench;
using ModelBench.Guard;
using ModelBench.Machines;
using ModelBench.Sessions;

if (args is [GuardHook.Option, string scopeFile, string logFile])
{
    return GuardHook.Run(scopeFile: scopeFile, logFile: logFile);
}

Dictionary<string, string> environment = Environment
    .GetEnvironmentVariables()
    .Cast<DictionaryEntry>()
    .ToDictionary(variable => $"{variable.Key}", variable => $"{variable.Value}", StringComparer.Ordinal);
CommandLine commandLine = new CommandLine(
    new ClaudeSessions(environment),
    new ModelIdResolver(environment).ResolveAsync,
    environment,
    Console.Out)
{
    Machine = ThisMachine.Create(environment),
};
return (int)await UncaughtErrors.RunAndPrintErrorsAsync(
    () => commandLine.RunAsync(args, Environment.CurrentDirectory),
    Console.Error);
