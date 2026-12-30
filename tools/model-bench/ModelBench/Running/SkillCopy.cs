using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Sessions;

namespace ModelBench.Running;

public static class SkillCopy
{
    public static readonly IReadOnlyList<string> Paths =
    [
        "CLAUDE.md",
        WorkerInstructions.FileName,
        ".claude/agents",
        ".claude/hooks",
        ".claude/settings.json",
        ".claude/skills",
        ".githooks/install",
        ".githooks/pre-push",
        "tools/wait-job",
        "tools/pr-status",
        "tools/shared",
    ];

    private const string OriginName = "origin";

    public static string LocateOrigin(string workFolder) => Path.Combine(workFolder, "origin.git");

    public static void CreateOrigin(Workspace copy)
    {
        Git.Run(copy.WorkFolder, copy.GitEnvironment, "init", "--quiet", "--bare", copy.OriginFolder);
        Git.Run(copy.Root, copy.GitEnvironment, "remote", "add", OriginName, copy.OriginFolder);
        Git.Run(copy.Root, copy.GitEnvironment, "push", "--quiet", "--set-upstream", OriginName, "HEAD");
    }

    // Git starts the script, because it also finds its own `sh` where none is on the PATH.
    public static void InstallGitHook(Workspace copy) =>
        Git.Run(
            copy.Root,
            copy.GitEnvironment,
            "-c",
            "alias.install-hook=!sh .githooks/install",
            "install-hook");

    // Only for a copy that no session has worked in yet: git runs in it.
    public static void PointAtOriginFor(ModelChoice model, Workspace copy)
    {
        if (model.IsLocal && copy.HasSkills)
        {
            Git.Run(
                copy.Root,
                copy.GitEnvironment,
                "remote",
                "set-url",
                OriginName,
                DockerSandbox.LocateInside(copy.OriginFolder));
        }
    }

    public static void Commit(Workspace copy, string message)
    {
        Git.Run(copy.Root, copy.GitEnvironment, "add", "--all", "--force");
        Git.Run(
            copy.Root,
            Git.WithFixedDate(copy.GitEnvironment),
            "commit",
            "--quiet",
            "--allow-empty",
            "--message",
            message);
    }

    public static void FetchOrigin(Workspace from, Workspace to)
    {
        Git.Run(
            to.WorkFolder,
            to.GitEnvironment,
            $"--git-dir={to.OriginFolder}",
            "fetch",
            "--quiet",
            from.OriginFolder,
            "+refs/heads/*:refs/heads/*");
        Git.Run(to.Root, to.GitEnvironment, "fetch", "--quiet", OriginName);
    }
}
