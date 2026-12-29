using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class RoleSessions(
    ISessionRunner runner,
    Func<ModelChoice, Task<string>> resolveModelAsync,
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
        string exactModel = await resolveModelAsync(start.Model);
        return new RoleSession(
            runner,
            CreateRequest(start, exactModel, guard),
            new GuardedPlace(workspace, guard, wrapper),
            options.Limits,
            record);
    }

    private SessionRequest CreateRequest(RoleStart start, string exactModel, GuardFiles guard)
    {
        CallLimits whole = options.Limits.Left(turnsUsed: 0, timeUsed: TimeSpan.Zero);
        return new SessionRequest(
            Folder: start.Workspace.Root,
            TempFolder: start.Workspace.TempFolder,
            Model: start.Model,
            ExactModel: exactModel,
            Role: start.Role,
            Prompt: "",
            ResumeId: "",
            TurnsLeft: whole.Turns,
            TimeLeft: whole.Time,
            ExtraEnvironment: start.Workspace.GitEnvironment,
            SettingsFile: guard.SettingsFile,
            Skills: FindSkills(start.Workspace));
    }

    private static SkillSet FindSkills(Workspace workspace) =>
        workspace.HasSkills ? SkillSet.Full : SkillSet.None;
}

public sealed record RoleStart(Ticket Ticket, Role Role, ModelChoice Model, Workspace Workspace, bool CanBuild);

public sealed record GuardedPlace(Workspace Workspace, GuardFiles Guard, ShellWrapper Wrapper);
