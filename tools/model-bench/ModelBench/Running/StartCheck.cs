using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Guard;
using ModelBench.Local;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class StartCheck(ISessionRunner sessions) : IStartCheck
{
    private const string Failure = "The start check";

    private const int TrialTurns = 5;

    private const int TrialMinutes = 5;

    private static readonly ModelChoice TrialModel = new ModelChoice(Name: "haiku", Level: "low");

    private static readonly SourceFile[] TrivialProject =
    [
        new SourceFile(
            "Trivial.csproj",
            """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
              </PropertyGroup>
            </Project>
            """u8.ToArray()),
        new SourceFile("Trivial.cs", "public static class Trivial { }"u8.ToArray()),
    ];

    public string RulesCheckedFrom { get; init; } = TemporaryFolder.RunnerTemp;

    public async Task ThrowIfStartFailsAsync(StartCheckRequest request)
    {
        await BuildTrivialProjectAsync(request.Options);
        await using OneCallMockModel mockModel = await OneCallMockModel.StartAsync();
        foreach (SkillSet skills in request.TrialSkills)
        {
            await TrySessionAsync(request, skills, mockModel.Address);
        }
    }

    private async Task BuildTrivialProjectAsync(RunOptions options)
    {
        ParentFolderRules.ThrowIfAnyApply(RulesCheckedFrom, CopyKind.WithoutSkills);
        using GradingCopy copy = GradingCopy.Create(TrivialProject);
        ProcessRequest build = new ProcessRequest(
            FileName: "dotnet",
            Arguments: ["build"],
            Environment: copy.Environment,
            Folder: copy.Root,
            Input: "",
            TimeLimit: TimeSpan.FromMinutes(options.Limits.BuildMinutes));
        BuildRun run = await options.BuildHost.RunAsync(copy.Root, build);
        if (run is not Ran { Outcome: Finished { ExitCode: 0 } })
        {
            throw new InvalidOperationException($"{Failure}: a trivial project does not build. {DescribeBuild(run)}");
        }
    }

    private static string DescribeBuild(BuildRun run) => run switch
    {
        Ran { Outcome: Finished finished } => $"{finished.Output}{finished.Errors}",
        Ran { Outcome: TimedOut } => "It reached the time limit of a build.",
        Lost lost => lost.Why,
        _ => $"{run}",
    };

    private async Task TrySessionAsync(StartCheckRequest request, SkillSet skills, string address)
    {
        using TemporaryFolder folder = TemporaryFolder.Create("start-check");
        using RunRecord record = new RunRecord(Path.Combine(folder.Path, "run"));
        CopyKind kind = skills == SkillSet.None ? CopyKind.WithoutSkills : CopyKind.WithSkills;
        Workspace workspace = Workspace.Create(request.Files, request.Ticket, record.CreateFolder("run"), kind);
        string home = Path.Combine(folder.Path, "home");
        TrialSessions trial = new TrialSessions(sessions, MockModelVariables.For(address, home));
        Limits limits = request.Options.Limits with { Turns = TrialTurns, SessionMinutes = TrialMinutes };
        RoleSessions roles = new RoleSessions(
            trial,
            model => Task.FromResult(new LoadedModel(model.Name, ContextSize: 0)),
            request.Options with { Limits = limits });
        Setup setup = new Setup(TrialModel, new NoReviewer(), ReviewMethod.WithoutSkills);
        RoleStart start = RoleStart.OfWriter(request.Ticket, setup, workspace) with { Skills = skills };

        RoleSession session = await roles.OpenAsync(start, record);
        SessionOutcome outcome = await session.AskAsync($"Run {OneCallMockModel.Command}, then answer: ok");

        ThrowIfFailed(outcome, trial, session.GuardLogFile);
    }

    private static void ThrowIfFailed(SessionOutcome outcome, TrialSessions trial, string guardLog)
    {
        if (outcome is not Completed)
        {
            throw new InvalidOperationException(
                $"{Failure}: a trial session did not end as completed. {DescribeSession(outcome)}");
        }

        if (GuardLog.ReadCalls(guardLog).All(entry => entry.Call.Id != OneCallMockModel.CallId))
        {
            throw new InvalidOperationException(
                $"{Failure}: the guard log does not hold its Bash call, `{OneCallMockModel.Command}`.");
        }

        ToolResult? result = trial.Results.FirstOrDefault(entry => entry.CallId == OneCallMockModel.CallId);
        if (result is not { IsError: false })
        {
            throw new InvalidOperationException(
                $"{Failure}: its Bash call, `{OneCallMockModel.Command}`, failed. {result?.Text}");
        }
    }

    private static string DescribeSession(SessionOutcome outcome) => outcome switch
    {
        ModelFailed failed => $"{failed.Reason}",
        Broken broken => broken.Reason,
        _ => $"{outcome}",
    };

    private sealed class TrialSessions(ISessionRunner inner, IReadOnlyDictionary<string, string> variables)
        : ISessionRunner
    {
        public IReadOnlyList<ToolResult> Results { get; private set; } = [];

        public async Task<SessionRun> RunAsync(SessionRequest request)
        {
            Dictionary<string, string> environment = new Dictionary<string, string>(
                request.ExtraEnvironment,
                StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> variable in variables)
            {
                environment[variable.Key] = variable.Value;
            }

            SessionRun run = await inner.RunAsync(request with { ExtraEnvironment = environment });
            Results = run.Transcript.ToolResults;
            return run;
        }
    }
}

public interface IStartCheck
{
    Task ThrowIfStartFailsAsync(StartCheckRequest request);
}

public sealed record StartCheckRequest(
    RepositoryFiles Files,
    Ticket Ticket,
    RunOptions Options,
    IReadOnlyList<SkillSet> TrialSkills)
{
    public static IEnumerable<Ticket> ListRunTickets(
        RepositoryFiles files,
        IReadOnlyList<Ticket> named,
        StageArguments stage)
    {
        if (named.Count > 0)
        {
            return named;
        }

        IReadOnlyList<Ticket> tickets = Ticket.ReadAll(files.BenchFolder);
        return stage is NoStage
            ? tickets.Where(ticket => File.Exists(ticket.ReferenceDiff))
            : tickets.Where(ticket => ScreenTickets.Names.Contains(ticket.Name));
    }

    public static IEnumerable<SkillSet> ListTrialSkills(IReadOnlyList<Setup> setups) =>
        setups.Where(setup => setup.HasClaudeRole).Select(setup => setup.WriterSkills);

    public static IEnumerable<SkillSet> ListTrialSkills(IReadOnlyList<ModelChoice> reviewers) =>
        reviewers.Any(model => !model.IsLocal) ? ReviewTest.SkillSets : [];

    public static IEnumerable<SkillSet> ListSpecReviewTrialSkills(IReadOnlyList<ModelChoice> reviewers) =>
        reviewers.Any(model => !model.IsLocal) ? [SkillSet.WithoutSubagents] : [];

    public static IEnumerable<SkillSet> ListLadderTrialSkills(IReadOnlyList<Setup> setups) =>
        ListTrialSkills(setups).Concat(setups.Any(setup => setup.HasClaudeRole) ? [SkillSet.None] : []);
}
