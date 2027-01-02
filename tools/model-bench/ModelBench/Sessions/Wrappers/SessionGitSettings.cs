using ModelBench.Copies;
using ModelBench.Sandbox;

namespace ModelBench.Sessions.Wrappers;

internal static class SessionGitSettings
{
    private const string PathBelowHome = "runner/git-settings";

    public static ProcessRequest HandIn(SessionRequest request, string homeFolder, ProcessRequest command)
    {
        if (!request.ExtraEnvironment.TryGetValue(Git.SettingsVariable, out string? ofTheRunner))
        {
            return command;
        }

        HomeFolder.WriteNew(homeFolder, new HomeFile(PathBelowHome, File.ReadAllText(ofTheRunner)));
        return command with
        {
            Environment = new Dictionary<string, string>(command.Environment)
            {
                [Git.SettingsVariable] = DockerSandbox.LocateInside(Path.Combine(homeFolder, PathBelowHome)),
            },
        };
    }
}
