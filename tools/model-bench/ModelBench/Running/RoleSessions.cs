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
            Skills: FindSkills(workspace),
            StartTree: workspace.StartTree,
            CanBuild: start.CanBuild,
            Wrapper: wrapper);
        GuardFiles guard = GuardHook.WriteSettings(record.CreateFolder("guard").Path, scope);
        LoadedModel model = await loadModelAsync(start.Model);
        if (start.Model.IsLocal && workspace.HasSkills)
        {
            SkillCopy.PointAtOriginInSandbox(workspace);
        }

        Limits limits = options.Limits with
        {
            Turns = RequestCap.CountTurns(start.Model, FindSkills(workspace), options.Limits.Turns),
        };
        return new RoleSession(
            runner,
            CreateRequest(start, model, guard, limits),
            new GuardedPlace(workspace, guard, wrapper),
            limits,
            record);
    }

    private static SessionRequest CreateRequest(RoleStart start, LoadedModel model, GuardFiles guard, Limits limits)
    {
        CallLimits whole = limits.Left(turnsUsed: 0, timeUsed: TimeSpan.Zero);
        return new SessionRequest(
            Folder: start.Workspace.Root,
            TempFolder: start.Workspace.TempFolder,
            Model: start.Model,
            ExactModel: model.ExactId,
            Role: start.Role,
            Prompt: "",
            ResumeId: "",
            TurnsLeft: whole.Turns,
            TimeLeft: whole.Time,
            ExtraEnvironment: start.Workspace.GitEnvironment,
            SettingsFile: guard.SettingsFile,
            Skills: FindSkills(start.Workspace))
        {
            ContextSize = model.ContextSize,
            WorkFolder = start.Workspace.WorkFolder,
            Wrapper = start.Setup.LocalWrapper,
        };
    }

    private static SkillSet FindSkills(Workspace workspace) =>
        workspace.HasSkills ? SkillSet.Full : SkillSet.None;
}

public sealed record RoleStart(Ticket Ticket, Role Role, Setup Setup, Workspace Workspace, bool CanBuild)
{
    public ModelChoice Model => Setup.ModelOf(Role);
}

public sealed record GuardedPlace(Workspace Workspace, GuardFiles Guard, ShellWrapper Wrapper);
