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
            Skills: SkillSet.None,
            StartTree: workspace.StartTree,
            CanBuild: start.CanBuild,
            Wrapper: wrapper);
        GuardFiles guard = GuardHook.WriteSettings(record.CreateFolder("guard").Path, scope);
        LoadedModel model = await loadModelAsync(start.Model);
        return new RoleSession(
            runner,
            CreateRequest(start, model, guard),
            new GuardedPlace(workspace, guard, wrapper),
            options.Limits,
            record);
    }

    private SessionRequest CreateRequest(RoleStart start, LoadedModel model, GuardFiles guard)
    {
        CallLimits whole = options.Limits.Left(turnsUsed: 0, timeUsed: TimeSpan.Zero);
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
            Skills: SkillSet.None)
        {
            ContextSize = model.ContextSize,
            WorkFolder = start.Workspace.WorkFolder,
            Wrapper = start.Setup.LocalWrapper,
        };
    }
}

public sealed record RoleStart(Ticket Ticket, Role Role, Setup Setup, Workspace Workspace, bool CanBuild)
{
    public ModelChoice Model => Setup.ModelOf(Role);
}

public sealed record GuardedPlace(Workspace Workspace, GuardFiles Guard, ShellWrapper Wrapper);
