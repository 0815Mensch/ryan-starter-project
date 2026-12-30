using System.Diagnostics;
using System.Globalization;
using ModelBench.Authoring;
using ModelBench.Bubblewrap;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Judging;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench;

public sealed class CommandLine(
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    IReadOnlyDictionary<string, string> environment,
    TextWriter output)
{
    private const int LargestNumber = 10_000;

    private const int UsualRepeats = 3;

    private const string SelfTestFlag = "--self-test";

    private const string RegradeFlag = "--regrade";

    private const string JudgeFlag = "--judge";

    private const string ReferenceFlag = "--reference";

    private static readonly Limits UsualLimits = new Limits(Turns: 200, SessionMinutes: 60, BuildMinutes: 10);

    private static readonly string Usage =
        $"""
        modelbench <setup>... [--ticket <name>]... [options]
        modelbench --wrappers <list> --models <list> [options]
        modelbench --wrappers-skills --models <list> [options]
        modelbench {ReviewCall.Option} <list> [options]
        modelbench --report [--results <folder>]
        modelbench {JudgeFlag} [options]
        modelbench {SelfTestFlag} [--ticket <name>]... [options]
        modelbench {ReferenceFlag} [--ticket <name>]... [options]
        modelbench {RegradeFlag} [options]
          <setup>                writer[@level][/reviewer[@level]][+skills][~wrapper], such as haiku@low,
                                 haiku@low/opus@high+skills or gpt-oss:20b
          --wrappers, --models   the first stage: each wrapper runs each local model once on each of its tickets
          --wrappers-skills      the second stage: the two best wrappers of the first run the models with skills
          {SelfTestFlag}            test the tickets themselves, all or those named
          {ReviewCall.Option} <list>   the review test: each model, such as haiku,gpt-oss:20b, reviews every
                                 planted case
          {ReferenceFlag}            let Fable write the reference.diff of the tickets, all or those named
          {RegradeFlag}              grade the current results built on this computer again in the sandbox,
                                 without a session
          --ticket <name>        a folder of tools/model-bench/tickets, once for each ticket; without it
                                 the setups climb the ticket tiers
          --repeats <n>          runs of each setup on a named ticket, usually {UsualRepeats}
          --max-turns <n>        turns of a session, usually {UsualLimits.Turns}
          --session-minutes <n>  time of a session, usually {UsualLimits.SessionMinutes}
          --build-minutes <n>    time of a build or test run, usually {UsualLimits.BuildMinutes}
          --builds <place>       where builds and tests run: sandbox (usual), local or bwrap (bubblewrap,
                                 on Linux)
          --results <folder>     where results are kept, a folder named {ResultStore.FolderName}
          {JudgeFlag}                score the current passing changes and references, match review findings
          --report               tables of the stored results, also saved there as {Report.FileName}
        """;

    private static readonly Dictionary<string, BuildPlace> Places =
        new Dictionary<string, BuildPlace>(StringComparer.Ordinal)
        {
            ["local"] = BuildPlace.Local,
            ["sandbox"] = BuildPlace.Sandbox,
            ["bwrap"] = BuildPlace.Bubblewrap,
        };

    private static readonly Dictionary<string, Func<RunCommand, string, RunCommand>> Options =
        new Dictionary<string, Func<RunCommand, string, RunCommand>>(StringComparer.Ordinal)
        {
            ["--ticket"] = (command, value) => command with { TicketNames = [.. command.TicketNames, value] },
            ["--repeats"] = (command, value) => command with { Repeats = ParseNumber(value) },
            [SharedOptions.MaxTurns] = (command, value) =>
                command with { Limits = command.Limits with { Turns = ParseNumber(value) } },
            [SharedOptions.SessionMinutes] = (command, value) =>
                command with { Limits = command.Limits with { SessionMinutes = ParseNumber(value) } },
            [SharedOptions.BuildMinutes] = (command, value) =>
                command with { Limits = command.Limits with { BuildMinutes = ParseNumber(value) } },
            [SharedOptions.Builds] = (command, value) => command with { Builds = ParsePlace(value) },
            [SharedOptions.Results] = (command, value) => command with { ResultsFolder = ParseResultsFolder(value) },
        };

    public Uri ModelServer { get; init; } = OllamaServer.UsualAddress;

    public string SandboxProgramName { get; init; } = SandboxProgram.UsualName;

    public static RunCommand Parse(IReadOnlyList<string> arguments, RepositoryFiles files) =>
        Parse(new NoStage(arguments), files);

    private static RunCommand Parse(StageArguments arguments, RepositoryFiles files)
    {
        RunCommand command = ParseArguments(arguments.CommandArguments, files);
        StageRecords records = new StageRecords(command.ResultsFolder);
        Setup[] setups = records.CompleteSetups([.. arguments.ListSetups(records), .. command.Setups], command.Builds);
        return CheckSetups(command with { Setups = setups });
    }

    private static RunCommand ParseArguments(IReadOnlyList<string> arguments, RepositoryFiles files)
    {
        string results = Path.Combine(files.Root, ResultStore.FolderName);
        RunCommand command = new RunCommand(
            Setups: [], TicketNames: [], Repeats: UsualRepeats, Limits: UsualLimits,
            Builds: BuildPlace.Sandbox, ResultsFolder: results, Task: BenchTask.Runs);
        Queue<string> left = new Queue<string>(arguments);
        while (left.TryDequeue(out string? argument))
        {
            command = argument switch
            {
                "--report" => WithTask(command, BenchTask.Report),
                SelfTestFlag => WithTask(command, BenchTask.SelfTest),
                RegradeFlag => WithTask(command, BenchTask.Regrade),
                JudgeFlag => WithTask(command, BenchTask.Judge),
                ReferenceFlag => WithTask(command, BenchTask.Reference),
                _ when argument.StartsWith("--", StringComparison.Ordinal) => SetOption(command, argument, left),
                _ => command with { Setups = [.. command.Setups, Setup.Parse(argument)] },
            };
        }

        return command;
    }

    public async Task<ExitCode> RunAsync(IReadOnlyList<string> arguments, string currentFolder)
    {
        try
        {
            RepositoryFiles files = FindRepository(currentFolder);
            if (arguments.Contains(ReviewCall.Option))
            {
                return await RunReviewTestAsync(ReviewCall.Read(arguments), files);
            }

            StageArguments stage = StageArguments.Read(arguments);
            RunCommand command = Parse(stage, files);
            return command.Task switch
            {
                BenchTask.Report => await ReportAsync(command.ResultsFolder, files),
                BenchTask.SelfTest => await RunSelfTestsAsync(command, files),
                BenchTask.Regrade => await RegradeAsync(command, files),
                BenchTask.Reference => await CreateReferencesAsync(command, files),
                BenchTask.Judge => await new JudgeRun(files, sessions, resolveModelAsync, output).RunAsync(command),
                _ => await RunSetupsAsync(command, files, stage),
            };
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

    private static RunCommand WithTask(RunCommand command, BenchTask task) =>
        command.Task is BenchTask.Runs || command.Task == task
            ? command with { Task = task }
            : throw new FormatException(
                $"--report, {JudgeFlag}, {ReferenceFlag}, {RegradeFlag} and {SelfTestFlag} cannot be used together.");

    private static RunCommand CheckSetups(RunCommand command)
    {
        string refusal = (command.Task, command.Setups.Count) switch
        {
            (BenchTask.Runs, 0) => "Name at least one setup.",
            (BenchTask.Runs, _) when command.TicketNames.Count == 0 && command.Repeats != UsualRepeats =>
                $"--repeats needs --ticket: the tiers are climbed with {UsualRepeats} runs of each ticket.",
            (BenchTask.SelfTest, > 0) => $"{SelfTestFlag} takes no setup.",
            (BenchTask.Report, > 0) => "--report takes no setup: it reads the stored results.",
            (BenchTask.Regrade, > 0) => $"{RegradeFlag} takes no setup: it grades the stored results.",
            (BenchTask.Regrade, _) when command.Builds != BuildPlace.Sandbox =>
                $"{RegradeFlag} grades in the sandbox: leave --builds out.",
            (BenchTask.Regrade, _) when command.TicketNames.Count > 0 =>
                $"{RegradeFlag} takes no --ticket: it grades every current local result.",
            (BenchTask.Reference, > 0) => $"{ReferenceFlag} takes no setup: its sessions are fixed.",
            (BenchTask.Reference, _) when command.Builds == BuildPlace.Bubblewrap =>
                $"{ReferenceFlag} uses skills, which --builds bwrap refuses.",
            (BenchTask.Reference, _) => Reference.SolvingSetup.RefuseUnbuilt(),
            (BenchTask.Judge, > 0) => $"{JudgeFlag} takes no setup: it scores the stored results.",
            (BenchTask.Judge, _) when command.TicketNames.Count > 0 =>
                $"{JudgeFlag} takes no --ticket: it scores every current passing change.",
            _ => "",
        };
        return refusal.Length == 0 ? command : throw new FormatException(refusal);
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

    private static Ticket[] FindTickets(IReadOnlyList<string> names, RepositoryFiles files) =>
        [.. names.Select(name => FindTicket(name, files))];

    private static IReadOnlyList<Ticket> SelectTickets(RunCommand command, RepositoryFiles files) =>
        command.TicketNames.Count == 0 ? Ticket.ReadAll(files.BenchFolder) : FindTickets(command.TicketNames, files);

    private IBuildHost CreateBuildHost(RunCommand command, RepositoryFiles files) => command.Builds switch
    {
        BuildPlace.Sandbox => SandboxBuildHost.Create(files, CreateSandboxProgram()),
        BuildPlace.Local => new LocalBuildHost(environment),
        BuildPlace.Bubblewrap when OperatingSystem.IsLinux() =>
            new BubblewrapBuildHost(files, command.ResultsFolder, environment),
        BuildPlace.Bubblewrap => throw new InvalidOperationException("--builds bwrap needs Linux."),
        _ => throw new UnreachableException(),
    };

    private SandboxProgram CreateSandboxProgram() => new SandboxProgram(SandboxProgramName, environment);

    private async Task<ExitCode> ReportAsync(string resultsFolder, RepositoryFiles files)
    {
        string report = Report.Write(ReportInputs.Read(files, resultsFolder));
        Directory.CreateDirectory(resultsFolder);
        await File.WriteAllTextAsync(Path.Combine(resultsFolder, Report.FileName), report);
        await output.WriteAsync(report);
        return ExitCode.Done;
    }

    private async Task<ExitCode> RunSelfTestsAsync(RunCommand command, RepositoryFiles files)
    {
        IReadOnlyList<Ticket> tickets = SelectTickets(command, files);
        TimeSpan buildLimit = TimeSpan.FromMinutes(command.Limits.BuildMinutes);
        SelfTest selfTest = new SelfTest(files, CreateBuildHost(command, files), buildLimit, output);
        return await selfTest.AreReadyAsync(tickets) ? ExitCode.Done : ExitCode.Stopped;
    }

    private async Task<ExitCode> CreateReferencesAsync(RunCommand command, RepositoryFiles files)
    {
        ResultStore store = new ResultStore(Path.Combine(command.ResultsFolder, Reference.StoreFolder));
        RunOptions runOptions = CreateOptions(command, files) with { Store = store };
        SolverSessions solvers = new SolverSessions(sessions, resolveModelAsync, TimeProvider.System);
        Reference reference = new Reference(files, solvers, runOptions, output);
        bool isDone = await reference.CreateOrDeleteAllAsync(SelectTickets(command, files));
        return isDone ? ExitCode.Done : ExitCode.Stopped;
    }

    private async Task<ExitCode> RegradeAsync(RunCommand command, RepositoryFiles files)
    {
        Regrade regrade = new Regrade(files, resolveModelAsync, CreateOptions(command, files), output);
        int graded = await regrade.RunAsync();
        await output.WriteLineAsync($"Results graded again: {graded}");
        return ExitCode.Done;
    }

    private RunOptions CreateOptions(RunCommand command, RepositoryFiles files) =>
        new RunOptions(new ResultStore(command.ResultsFolder), command.Limits, CreateBuildHost(command, files));

    private async Task<ExitCode> RunSetupsAsync(RunCommand command, RepositoryFiles files, StageArguments stage)
    {
        Ticket[] named = FindTickets(command.TicketNames, files);
        RunOptions options = CreateOptions(command, files);
        using LocalModels models = new LocalModels(ModelServer);
        ISessionRunner runner = CreateRunner(command.Setups.Any(setup => setup.HasLocalRole), models, files);
        TicketRun run = new TicketRun(files, runner, model => models.LoadAsync(model, resolveModelAsync), options);
        RepeatedRuns repeated = new RepeatedRuns(run, options, TimeProvider.System, output);
        if (stage is not NoStage)
        {
            return await new StageCommand(repeated, run, files, command.ResultsFolder, output).RunAsync(stage);
        }

        SetupRuns runs = new SetupRuns(repeated, output);
        bool isDone = named.Length > 0
            ? await runs.RunNamedAsync(command.Setups, named, command.Repeats)
            : await runs.ClimbAsync(command.Setups, Ticket.ReadAll(files.BenchFolder));
        return isDone ? ExitCode.Done : ExitCode.Stopped;
    }

    private ISessionRunner CreateRunner(bool hasLocalModel, LocalModels models, RepositoryFiles files) =>
        hasLocalModel ? new SessionsByModel(sessions, models.CreateSessions(files, CreateSandboxProgram())) : sessions;

    private async Task<ExitCode> RunReviewTestAsync(ReviewCall call, RepositoryFiles files)
    {
        RunCommand command = ParseArguments(call.Options, files);
        call.ThrowIfNotPossibleIn(command.Builds);
        using LocalModels models = new LocalModels(ModelServer);
        ISessionRunner runner = CreateRunner(call.Reviewers.Any(model => model.IsLocal), models, files);
        ReviewBench bench = new ReviewBench(
            files, runner, model => models.LoadAsync(model, resolveModelAsync), CreateOptions(command, files),
            command.ResultsFolder, TimeProvider.System, output);
        ReviewTestResult result = await new ReviewTest(bench).RunAsync(call.Reviewers);
        return result is ReviewTestResult.Done ? ExitCode.Done : ExitCode.Stopped;
    }
}
