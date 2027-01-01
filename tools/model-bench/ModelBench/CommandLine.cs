using System.Diagnostics;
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
using ModelBench.Sessions.Wrappers.Skills;

namespace ModelBench;

public sealed partial class CommandLine(
    ISessionRunner sessions,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    IReadOnlyDictionary<string, string> environment,
    TextWriter output)
{
    private const int UsualRepeats = 3;

    private const string SelfTestFlag = "--self-test";

    private const string RegradeFlag = "--regrade";

    private const string JudgeFlag = "--judge";

    private const string ReferenceFlag = "--reference";

    private const string SpecTestFlag = "--spec-test";

    private static readonly Limits UsualLimits = new Limits(Turns: 200, SessionMinutes: 60, BuildMinutes: 10);

    private static readonly string Usage =
        $"""
        modelbench <setup>... [--ticket <name>]... [options]
        modelbench --wrappers-skills <list> --models <list> [options]
        modelbench --finals <list> --models <list> [options]
        modelbench {ReviewCall.Option} <list> [options]
        modelbench --report [--results <folder>]
        modelbench {JudgeFlag} [options]
        modelbench {SelfTestFlag} [--ticket <name>]... [options]
        modelbench {ReferenceFlag} [--ticket <name>]... [options]
        modelbench {ReferenceSpecFlag} [--ticket <name>]... [options]
        modelbench {SpecTestFlag} <setup>... [--ticket <name>]... [--repeats <n>] [options]
        modelbench {RegradeFlag} [options]
        modelbench {LaunchCheck.Option}
        modelbench {RehearsalCall.Option} [<model>] [--list] [options]
          <setup>                writer[@level][/reviewer[@level]]+skills[-continuous][~wrapper], such as
                                 haiku@low+skills or gpt-oss:20b+skills~pi; without +skills a setup
                                 is refused, since runs without skills are only the fallback
          --wrappers-skills, --models   the screen, with skills and reviews by handoff: each wrapper runs
                                 each local model once on each ticket of the screen
          --finals <list>        the finalists of these wrappers run 3 times each, and the winner is recorded
          {SelfTestFlag}            test the tickets themselves, all or those named
          {ReviewCall.Option} <list>   the review test: each model, such as haiku,gpt-oss:20b, reviews every case
                                 with skills, and without them only if it fails nearly everything
          {ReferenceFlag}            let Fable write the reference.diff of the tickets, all or those named
          {ReferenceSpecFlag}       let Fable write the spec.md of the tickets that have none, all or those named
          {SpecTestFlag}            the spec test: each setup, with +skills or +skills-continuous, writes a spec of each
                                 ticket, all or those named; no code is built or graded
          {RegradeFlag}              grade the current results built on this computer again in the sandbox,
                                 without a session
          {RehearsalCall.Option} [<model>]   one short run of each wrapper and skill mode, to find faults early;
                                 --list only names them. Usually gpt-oss:20b on {RehearsalCall.DefaultTicket}
          {LaunchCheck.Option}         print the hashes of what Claude Code sends first, to compare computers
          --ticket <name>        a folder of tools/model-bench/tickets, once for each ticket; without it
                                 the setups climb the ticket tiers
          --repeats <n>          runs of each setup on each ticket it is given, usually {UsualRepeats}
          --max-turns <n>        turns of a session, usually {UsualLimits.Turns}
          --session-minutes <n>  time of a session, usually {UsualLimits.SessionMinutes}
          --build-minutes <n>    time of a build or test run, usually {UsualLimits.BuildMinutes}
          --builds <place>       where builds and tests run: sandbox (usual), local or bwrap (bubblewrap,
                                 on Linux)
          --results <folder>     where results are kept, a folder named {ResultStore.FolderName}
          {JudgeFlag}                score the current passing changes, references and the specs of
                                 the spec test, match review findings
          --report               tables of the stored results, also saved there as {Report.FileName}
        """;

    public Uri ModelServer { get; init; } = OllamaServer.UsualAddress;

    public string SandboxProgramName { get; init; } = SandboxProgram.UsualName;

    public SkillsLaunches SkillsLaunches { get; init; } = SkillsLaunches.Usual;

    public IStartCheck StartCheck { get; init; } = new StartCheck(sessions);

    public TimeProvider Time { get; init; } = TimeProvider.System;

    public static RunCommand Parse(IReadOnlyList<string> arguments, RepositoryFiles files) =>
        Parse(arguments, files, SkillsLaunches.Usual);

    public static RunCommand Parse(
        IReadOnlyList<string> arguments,
        RepositoryFiles files,
        SkillsLaunches skillsLaunches) =>
        Parse(new NoStage(arguments), files, skillsLaunches);

    private static RunCommand Parse(
        StageArguments arguments,
        RepositoryFiles files,
        SkillsLaunches skillsLaunches)
    {
        RunCommand command = ParseArguments(arguments.CommandArguments, files);
        ThrowIfWithoutSkills(command);
        StageRecords records = new StageRecords(command.ResultsFolder);
        Setup[] setups = records.CompleteSetups(
            [.. arguments.ListSetups(), .. command.Setups],
            command.Builds,
            skillsLaunches);
        return CheckSetups(command with { Setups = setups });
    }

    private static RunCommand ParseArguments(IReadOnlyList<string> arguments, RepositoryFiles files) =>
        ParseArguments(arguments, files, UsualLimits);

    private static RunCommand ParseArguments(
        IReadOnlyList<string> arguments,
        RepositoryFiles files,
        Limits startLimits)
    {
        RunCommand command = new RunCommand(
            Setups: [],
            TicketNames: [],
            Repeats: UsualRepeats,
            Limits: startLimits,
            Builds: BuildPlace.Sandbox,
            ResultsFolder: Path.Combine(files.Root, ResultStore.FolderName),
            Task: BenchTask.Runs);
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
                SpecTestFlag => WithTask(command, BenchTask.SpecTest),
                ReferenceSpecFlag => WithTask(command, BenchTask.ReferenceSpec),
                _ when argument.StartsWith("--", StringComparison.Ordinal) =>
                    ValueOptions.Apply(command, argument, left),
                _ => command with { Setups = [.. command.Setups, Setup.Parse(argument)] },
            };
        }

        return command;
    }

    public async Task<ExitCode> RunAsync(IReadOnlyList<string> arguments, string currentFolder)
    {
        try
        {
            RepositoryFiles files = RepositoryFiles.FindAbove(currentFolder);
            if (arguments.Contains(RehearsalCall.Option))
            {
                return await RehearseAsync(RehearsalCall.Read(arguments), files);
            }

            if (IsReviewTestCall(arguments))
            {
                return await RunEitherReviewTestAsync(arguments, files);
            }

            return arguments is [LaunchCheck.Option]
                ? await CheckLaunchAsync(files)
                : await RunTaskAsync(StageArguments.Read(arguments), files);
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

    private async Task<ExitCode> RunTaskAsync(StageArguments stage, RepositoryFiles files)
    {
        RunCommand command = Parse(stage, files, SkillsLaunches);
        return command.Task switch
        {
            BenchTask.Report => await ReportAsync(command.ResultsFolder, files),
            BenchTask.SelfTest => await RunSelfTestsAsync(command, files),
            BenchTask.Regrade => await RegradeAsync(command, files),
            BenchTask.Reference => await CreateReferencesAsync(command, files),
            BenchTask.SpecTest => await RunSpecTestAsync(command, files),
            BenchTask.ReferenceSpec => await CreateReferenceSpecsAsync(command, files),
            BenchTask.Judge => await new JudgeRun(files, sessions, resolveModelAsync, output).RunAsync(command),
            _ => await RunSetupsAsync(command, files, stage),
        };
    }

    private async Task<ExitCode> CheckLaunchAsync(RepositoryFiles files)
    {
        await new LaunchCheck(sessions, output).RunAsync(Path.Combine(files.Root, ResultStore.FolderName));
        return ExitCode.Done;
    }

    private static RunCommand WithTask(RunCommand command, BenchTask task) =>
        command.Task is BenchTask.Runs || command.Task == task
            ? command with { Task = task }
            : throw new FormatException(
                $"--report, {JudgeFlag}, {ReferenceFlag}, {ReferenceSpecFlag}, {RegradeFlag}, {SelfTestFlag} and "
                + $"{SpecTestFlag} cannot be used together.");

    private static IReadOnlyList<Ticket> SelectTickets(RunCommand command, RepositoryFiles files) =>
        command.TicketNames.Count == 0
            ? Ticket.ReadAll(files.BenchFolder)
            : Ticket.Find(command.TicketNames, files.BenchFolder);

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
        ReportInputs inputs = ReportInputs.Read(files, resultsFolder);
        CampaignState campaign = CampaignState.Read(files, inputs.CurrentTicketKeys);
        string report = Report.Write(inputs) + campaign.Describe();
        Directory.CreateDirectory(resultsFolder);
        await File.WriteAllTextAsync(Path.Combine(resultsFolder, Report.FileName), report);
        await output.WriteAsync(report);
        return ExitCode.Done;
    }

    private async Task<ExitCode> RunSelfTestsAsync(RunCommand command, RepositoryFiles files)
    {
        TimeSpan buildLimit = TimeSpan.FromMinutes(command.Limits.BuildMinutes);
        SelfTest selfTest = new SelfTest(files, CreateBuildHost(command, files), buildLimit, output);
        bool areReady = await selfTest.AreReadyAsync(SelectTickets(command, files));
        return areReady ? ExitCode.Done : ExitCode.Stopped;
    }

    private async Task<ExitCode> CreateReferencesAsync(RunCommand command, RepositoryFiles files)
    {
        ResultStore store = new ResultStore(Path.Combine(command.ResultsFolder, Reference.StoreFolder));
        RunOptions runOptions = CreateOptions(command, files) with { Store = store };
        SolverSessions solvers = new SolverSessions(sessions, resolveModelAsync, TimeProvider.System);
        Reference reference = new Reference(files, solvers, runOptions, output);
        Ticket.ThrowIfSpecMissing(SelectTickets(command, files));
        await ThrowIfStartFailsAsync(command, files, runOptions, [Reference.SolvingSetup.WriterSkills]);
        bool isDone = await reference.CreateOrDeleteAllAsync(SelectTickets(command, files));
        return isDone ? ExitCode.Done : ExitCode.Stopped;
    }

    private async Task<ExitCode> RegradeAsync(RunCommand command, RepositoryFiles files)
    {
        Regrade regrade = new Regrade(files, resolveModelAsync, CreateOptions(command, files), output);
        await output.WriteLineAsync($"Results graded again: {await regrade.RunAsync()}");
        return ExitCode.Done;
    }

    private RunOptions CreateOptions(RunCommand command, RepositoryFiles files) =>
        new RunOptions(new ResultStore(command.ResultsFolder), command.Limits, CreateBuildHost(command, files));

    private async Task<ExitCode> RunSetupsAsync(RunCommand command, RepositoryFiles files, StageArguments stage)
    {
        Ticket[] named = Ticket.Find(command.TicketNames, files.BenchFolder);
        RunOptions options = CreateOptions(command, files);
        Ticket.ThrowIfSpecMissing(StartCheckRequest.ListRunTickets(files, named, stage));
        using LocalModels models = new LocalModels(ModelServer);
        await ThrowIfContextTooSmallAsync(ListModels(command.Setups), models);
        IEnumerable<SkillSet> trialSkills = named.Length > 0
            ? StartCheckRequest.ListTrialSkills(command.Setups)
            : StartCheckRequest.ListLadderTrialSkills(command.Setups);
        await ThrowIfStartFailsAsync(command, files, options, trialSkills);
        ISessionRunner runner = CreateRunner(command.Setups.Any(setup => setup.HasLocalRole), models, files);
        TicketRun run = new TicketRun(files, runner, model => models.LoadAsync(model, resolveModelAsync), options);
        RepeatedRuns repeated = new RepeatedRuns(run, options, Time, output);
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

    private Task ThrowIfStartFailsAsync(
        RunCommand command,
        RepositoryFiles files,
        RunOptions options,
        IEnumerable<SkillSet> trialSkills) =>
        StartCheck.ThrowIfStartFailsAsync(new StartCheckRequest(
            files,
            SelectTickets(command, files)[0],
            options,
            [.. trialSkills.Distinct()]));

    private ISessionRunner CreateRunner(bool hasLocalModel, LocalModels models, RepositoryFiles files) => hasLocalModel
        ? new SessionsByModel(claude: sessions, local: models.CreateSessions(files, CreateSandboxProgram()))
        : sessions;

    private async Task<ExitCode> RunReviewTestAsync(ReviewTestKind kind, ReviewCall call, RepositoryFiles files)
    {
        RunCommand command = ParseArguments(call.Options, files);
        call.ThrowIfNotPossibleIn(command.Builds);
        RunOptions options = CreateOptions(command, files);
        List<Ticket> tickets = [.. Ticket.ReadAll(files.BenchFolder).Where(kind.HasCases)];
        if (tickets.Count == 0 && kind.NoneToReview.Length > 0)
        {
            await output.WriteLineAsync(kind.NoneToReview);
            return ExitCode.Done;
        }

        Ticket.ThrowIfSpecMissing(tickets);
        using LocalModels models = new LocalModels(ModelServer);
        await ThrowIfContextTooSmallAsync(call.Reviewers, models);
        IEnumerable<SkillSet> trialSkills = kind.ListTrialSkills(call.Reviewers);
        await ThrowIfStartFailsAsync(command, files, options, trialSkills);
        ReviewBench bench = new ReviewBench(
            Files: files,
            Sessions: CreateRunner(call.Reviewers.Any(model => model.IsLocal), models, files),
            LoadModelAsync: model => models.LoadAsync(model, resolveModelAsync),
            Options: options,
            ResultsFolder: command.ResultsFolder,
            Time: Time,
            Output: output);
        ReviewTestResult result = await kind.RunAsync(bench, call.Reviewers);
        return result is ReviewTestResult.Done ? ExitCode.Done : ExitCode.Stopped;
    }
}
