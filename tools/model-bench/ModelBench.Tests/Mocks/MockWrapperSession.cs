using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

// A writer session of a local model, as a wrapper gets it, and how its program ended.
internal static class MockWrapperSession
{
    public const string CopyFolder = "/work/copy";

    public const string TempFolder = "/work/tmp";

    public const string GitSettings = "/work/git-settings";

    public static SessionRequest CreateRequest(string level = "nothink") => new SessionRequest(
        Folder: CopyFolder,
        TempFolder: TempFolder,
        Model: new ModelChoice(MockModelServer.Model, level),
        ExactModel: $"{MockModelServer.Model}@{MockModelServer.Digest}",
        Role: Role.Writer,
        Prompt: "Mend the shelf",
        ResumeId: "",
        TurnsLeft: 7,
        TimeLeft: TimeSpan.FromMinutes(3),
        ExtraEnvironment: new Dictionary<string, string> { ["GIT_CONFIG_GLOBAL"] = GitSettings },
        SettingsFile: "settings-of-the-guard.json",
        Skills: SkillSet.None)
    {
        ContextSize = MockModelServer.ContextSize,
    };

    public static Finished End(string output) => new Finished(ExitCode: 0, Output: output, Errors: "");
}
