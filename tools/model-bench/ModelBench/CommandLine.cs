using System.Globalization;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench;

public sealed class CommandLine(
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    TextWriter output)
{
    private const int LargestNumber = 10_000;

    private const int UsualRepeats = 3;

    private static readonly Limits UsualLimits = new Limits(Turns: 200, SessionMinutes: 60, BuildMinutes: 10);

    private static readonly string Usage =
        $"""
        modelbench <setup>... --ticket <name> [options]
          <setup>                writer[@level], such as haiku@low
          --ticket <name>        a folder of tools/model-bench/tickets
          --repeats <n>          runs of each setup, usually {UsualRepeats}
          --max-turns <n>        turns of a session, usually {UsualLimits.Turns}
          --session-minutes <n>  time of a session, usually {UsualLimits.SessionMinutes}
          --build-minutes <n>    time of a build or test run, usually {UsualLimits.BuildMinutes}; nothing is built yet
          --results <folder>     where results are kept, a folder named {ResultStore.FolderName}
        """;

    private static readonly Dictionary<string, Func<RunCommand, string, RunCommand>> Options =
        new Dictionary<string, Func<RunCommand, string, RunCommand>>(StringComparer.Ordinal)
        {
            ["--ticket"] = (command, value) => command with { TicketName = value },
            ["--repeats"] = (command, value) => command with { Repeats = ParseNumber(value) },
            ["--max-turns"] = (command, value) =>
                command with { Limits = command.Limits with { Turns = ParseNumber(value) } },
            ["--session-minutes"] = (command, value) =>
                command with { Limits = command.Limits with { SessionMinutes = ParseNumber(value) } },
            ["--build-minutes"] = (command, value) =>
                command with { Limits = command.Limits with { BuildMinutes = ParseNumber(value) } },
            ["--results"] = (command, value) => command with { ResultsFolder = ParseResultsFolder(value) },
        };

    public static RunCommand Parse(IReadOnlyList<string> arguments, RepositoryFiles files)
    {
        RunCommand command = new RunCommand(
            Setups: [],
            TicketName: "",
            Repeats: UsualRepeats,
            Limits: UsualLimits,
            ResultsFolder: Path.Combine(files.Root, ResultStore.FolderName));
        Queue<string> left = new Queue<string>(arguments);
        while (left.TryDequeue(out string? argument))
        {
            command = argument.StartsWith("--", StringComparison.Ordinal)
                ? SetOption(command, argument, left)
                : command with { Setups = [.. command.Setups.Append(ParseSetup(argument)).Distinct()] };
        }

        return command.Setups.Count > 0 ? command : throw new FormatException("Name at least one setup.");
    }

    public async Task<ExitCode> RunAsync(IReadOnlyList<string> arguments, string currentFolder)
    {
        try
        {
            RepositoryFiles files = FindRepository(currentFolder);
            return await RunAsync(Parse(arguments, files), files);
        }
        catch (FormatException exception)
        {
            await output.WriteLineAsync($"{exception.Message}\n\n{Usage}");
            return ExitCode.WrongCall;
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException)
        {
            await output.WriteLineAsync($"Stopped: {exception.Message}");
            return ExitCode.Stopped;
        }
    }

    private static RunCommand SetOption(RunCommand command, string name, Queue<string> left)
    {
        if (!Options.TryGetValue(name, out Func<RunCommand, string, RunCommand>? set))
        {
            throw new FormatException($"Unknown option: {name}");
        }

        return left.TryDequeue(out string? value)
            ? set(command, value)
            : throw new FormatException($"{name} needs a value.");
    }

    private static Setup ParseSetup(string text)
    {
        Setup setup = Setup.Parse(text);
        string refusal = setup.RefuseUnbuilt();
        return refusal.Length == 0 ? setup : throw new FormatException(refusal);
    }

    private static int ParseNumber(string text) =>
        int.TryParse(text, CultureInfo.InvariantCulture, out int number) && number is > 0 and <= LargestNumber
            ? number
            : throw new FormatException($"Not a whole number from 1 to {LargestNumber}: {text}");

    private static string ParseResultsFolder(string text)
    {
        string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(text));
        return Path.GetFileName(folder) == ResultStore.FolderName
            ? folder
            : throw new FormatException($"The results folder must be named {ResultStore.FolderName}: {text}");
    }

    private static RepositoryFiles FindRepository(string currentFolder)
    {
        for (DirectoryInfo? folder = new DirectoryInfo(currentFolder); folder is not null; folder = folder.Parent)
        {
            RepositoryFiles files = new RepositoryFiles(folder.FullName);
            if (Directory.Exists(files.BenchFolder))
            {
                return files;
            }
        }

        throw new InvalidOperationException("Start the benchmark inside its repository.");
    }

    private static Ticket FindTicket(string name, RepositoryFiles files)
    {
        IReadOnlyList<Ticket> tickets = Ticket.ReadAll(files.BenchFolder);
        return tickets.FirstOrDefault(ticket => ticket.Name == name)
            ?? throw new FormatException(
                $"--ticket needs one of: {string.Join(", ", tickets.Select(ticket => ticket.Name))}");
    }

    private async Task<ExitCode> RunAsync(RunCommand command, RepositoryFiles files)
    {
        Ticket ticket = FindTicket(command.TicketName, files);
        ResultStore store = new ResultStore(command.ResultsFolder);
        TicketRun run = new TicketRun(files, sessions, resolveModelAsync, store, command.Limits);
        foreach (Setup setup in command.Setups)
        {
            foreach (int repeat in Enumerable.Range(1, command.Repeats))
            {
                await output.WriteLineAsync($"{setup.FolderName} on {ticket.Name}, repeat {repeat}");
                TicketRunOutcome outcome = await run.RunAsync(ticket, setup, repeat);
                await output.WriteLineAsync($"  {outcome.Summary}");
                if (outcome is not Stored)
                {
                    return ExitCode.Stopped;
                }
            }
        }

        return ExitCode.Done;
    }
}

public sealed record RunCommand(
    IReadOnlyList<Setup> Setups,
    string TicketName,
    int Repeats,
    Limits Limits,
    string ResultsFolder);

public enum ExitCode
{
    Done,
    Stopped,
    WrongCall,
}
