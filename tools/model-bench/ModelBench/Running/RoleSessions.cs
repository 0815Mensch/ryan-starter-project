using ModelBench.Bubblewrap;
using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Local;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class RoleSessions(
    ISessionRunner runner,
    Func<ModelChoice, Task<LoadedModel>> loadModelAsync,
    RunOptions options)
{
    public async Task<RoleSession> OpenAsync(RoleStart start, RunRecord record)
    {
        Workspace workspace = start.Workspace;
        ShellWrapper wrapper =
            await options.BuildHost.PrepareRunAsync(start.Ticket, workspace, workspace.GitEnvironment);
        ShellScope scope = new ShellScope(
            Copy: workspace.Root,
            WorkFolder: workspace.WorkFolder,
            Skills: start.Skills,
            StartTree: workspace.StartTree,
            CanBuild: start.CanBuild,
            Wrapper: wrapper);
        string guardFolder = record.CreateFolder("guard").Path;
        GuardFiles guard = GuardHook.WriteSettings(guardFolder, scope);
        LoadedModel model = await loadModelAsync(start.Model);

        Budget budget = workspace.HasSkills && !start.IsOfOneSession
            ? new Budget(options.Limits.ForSkills(), record.Spent)
            : new Budget(options.Limits, new Spent());
        return new RoleSession(
            runner,
            CreateRequest(start, model, guard, budget.Left) with
            {
                OwnFolder = ClosedInGit.CreateFolder(guardFolder, wrapper),
            },
            new GuardedPlace(workspace, guard, wrapper),
            budget,
            record)
        {
            Disk = options.Disk,
        };
    }

    private static SessionRequest CreateRequest(
        RoleStart start,
        LoadedModel model,
        GuardFiles guard,
        CallLimits left) =>
        new SessionRequest(
            Folder: start.Workspace.Root,
            TempFolder: start.Workspace.TempFolder,
            Model: start.Model,
            ExactModel: model.ExactId,
            Role: start.Role,
            Prompt: "",
            ResumeId: "",
            TurnsLeft: left.Turns,
            TimeLeft: left.Time,
            ExtraEnvironment: start.Workspace.GitEnvironment,
            SettingsFile: guard.SettingsFile,
            Skills: start.Skills)
        {
            ContextSize = model.ContextSize,
            WorkFolder = start.Workspace.WorkFolder,
            Wrapper = start.Setup.LocalWrapper,
        };
}

public sealed record RoleStart(Ticket Ticket, Role Role, Setup Setup, Workspace Workspace, bool CanBuild)
{
    public ModelChoice Model => Setup.ModelOf(Role);

    public SkillSet Skills { get; init; } = Workspace.HasSkills ? SkillSet.Full : SkillSet.None;

    public bool IsOfOneSession { get; init; }

    public static RoleStart OfWriter(Ticket ticket, Setup setup, Workspace workspace) =>
        new RoleStart(ticket, Role.Writer, setup, workspace, CanBuild: true) { Skills = setup.WriterSkills };
}

public sealed record GuardedPlace(Workspace Workspace, GuardFiles Guard, ShellWrapper Wrapper);
