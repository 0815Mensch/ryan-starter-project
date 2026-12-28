using System.Globalization;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench;

public sealed class CommandLine(
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    IReadOnlyDictionary<string, string> environment,
    TextWriter output)
{
    private const int LargestNumber = 10_000;

    private const int UsualRepeats = 3;

    private static readonly Limits UsualLimits = new Limits(Turns: 200, SessionMinutes: 60, BuildMinutes: 10);

    private static readonly string Usage =
        $"""
        modelbench <setup>... --ticket <name> [options]
        modelbench --report [--results <folder>]
          <setup>                writer[@level], such as haiku@low
          --ticket <name>        a folder of tools/model-bench/tickets
          --repeats <n>          runs of each setup, usually {UsualRepeats}
          --max-turns <n>        turns of a session, usually {UsualLimits.Turns}
          --session-minutes <n>  time of a session, usually {UsualLimits.SessionMinutes}
          --build-minutes <n>    time of a build or test run, usually {UsualLimits.BuildMinutes}
          --builds <place>       where builds and tests run: local or sandbox, usually sandbox, which is not built yet
          --results <folder>     where results are kept, a folder named {ResultStore.FolderName}
          --report               tables of the stored results, also saved there as {Report.FileName}
        """;

    private static readonly Dictionary<string, BuildPlace> Places =
        new Dictionary<string, BuildPlace>(StringComparer.Ordinal)
        {
            ["local"] = BuildPlace.Local,
            ["sandbox"] = BuildPlace.Sandbox,
        };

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
            ["--builds"] = (command, value) => command with { Builds = ParsePlace(value) },
            ["--results"] = (command, value) => command with { ResultsFolder = ParseResultsFolder(value) },
        };

    public static RunCommand Parse(IReadOnlyList<string> arguments, RepositoryFiles files)
    {
        RunCommand command = new RunCommand(
            Setups: [],
            TicketName: "",
            Repeats: UsualRepeats,
            Limits: UsualLimits,
            Builds: BuildPlace.Sandbox,
            ResultsFolder: Path.Combine(files.Root, ResultStore.FolderName),
            IsReport: false);
        Queue<string> left = new Queue<string>(arguments);
        while (left.TryDequeue(out string? argument))
        {
            command = argument switch
            {
                "--report" => command with { IsReport = true },
                _ when argument.StartsWith("--", StringComparison.Ordinal) => SetOption(command, argument, left),
                _ => command with { Setups = [.. command.Setups.Append(ParseSetup(argument)).Distinct()] },
            };
        }

        return CheckSetups(command);
    }

    public async Task<ExitCode> RunAsync(IReadOnlyList<string> arguments, string currentFolder)
    {
        try
        {
            RepositoryFiles files = FindRepository(currentFolder);
            RunCommand command = Parse(arguments, files);
            return command.IsReport
                ? await ReportAsync(command.ResultsFolder, files)
                : await RunAsync(command, files);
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

    private static RunCommand CheckSetups(RunCommand command)
    {
        string refusal = (command.IsReport, command.Setups.Count) switch
        {
            (false, 0) => "Name at least one setup.",
            (true, > 0) => "--report takes no setup: it reads the stored results.",
            _ => "",
        };
        return refusal.Length == 0 ? command : throw new FormatException(refusal);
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

    private static BuildPlace ParsePlace(string text) =>
        Places.TryGetValue(text, out BuildPlace place)
            ? place
            : throw new FormatException($"--builds needs one of: {string.Join(", ", Places.Keys)}");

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

    private LocalBuildHost CreateBuildHost(BuildPlace place) =>
        place == BuildPlace.Local
            ? new LocalBuildHost(environment)
            : throw new InvalidOperationException("The sandbox is not built yet: call with --builds local.");

    private async Task<ExitCode> ReportAsync(string resultsFolder, RepositoryFiles files)
    {
        IReadOnlyList<RunResult> results = new ResultStore(resultsFolder).ReadAll();
        HashSet<string> ran = results.Select(result => result.Ticket).ToHashSet(StringComparer.Ordinal);
        Dictionary<string, string> ticketKeys = Ticket.ReadAll(files.BenchFolder)
            .Where(ticket => ran.Contains(ticket.Name))
            .ToDictionary(ticket => ticket.Name, ticket => RunKey.HashTicket(files, ticket), StringComparer.Ordinal);
        string report = Report.Write(results, ticketKeys);
        Directory.CreateDirectory(resultsFolder);
        await File.WriteAllTextAsync(Path.Combine(resultsFolder, Report.FileName), report);
        await output.WriteAsync(report);
        return ExitCode.Done;
    }

    private async Task<ExitCode> RunAsync(RunCommand command, RepositoryFiles files)
    {
        Ticket ticket = FindTicket(command.TicketName, files);
        RunOptions options = new RunOptions(
            new ResultStore(command.ResultsFolder),
            command.Limits,
            CreateBuildHost(command.Builds));
        TicketRun run = new TicketRun(files, sessions, resolveModelAsync, options);
        RepeatedRuns runs = new RepeatedRuns(run, options, TimeProvider.System, output);
        foreach (Setup setup in command.Setups)
        {
            IReadOnlyList<RunResult> results = await runs.RunAsync(ticket, setup, command.Repeats);
            if (results.Count < command.Repeats)
            {
                return ExitCode.Stopped;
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
    BuildPlace Builds,
    string ResultsFolder,
    bool IsReport);

public enum ExitCode
{
    Done,
    Stopped,
    WrongCall,
}
