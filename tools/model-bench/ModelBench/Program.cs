using System.Collections;
using ModelBench;
using ModelBench.Sessions;

Dictionary<string, string> environment = Environment
    .GetEnvironmentVariables()
    .Cast<DictionaryEntry>()
    .ToDictionary(variable => $"{variable.Key}", variable => $"{variable.Value}", StringComparer.Ordinal);
CommandLine commandLine = new CommandLine(
    new ClaudeSessions(environment),
    new ModelIdResolver(environment).ResolveAsync,
    environment,
    Console.Out);
return (int)await commandLine.RunAsync(args, Environment.CurrentDirectory);
