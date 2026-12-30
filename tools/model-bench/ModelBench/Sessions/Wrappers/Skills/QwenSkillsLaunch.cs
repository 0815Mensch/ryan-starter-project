using System.Text.Json.Nodes;
using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sessions.Wrappers.Subagents;

namespace ModelBench.Sessions.Wrappers.Skills;

// QwenLaunch stays as it is: a change there outdates the stored results without skills.
public sealed class QwenSkillsLaunch : IWrapperLaunch
{
    private const string ExcludeSwitch = "--exclude-tools";

    private const string SkillTool = "skill";

    private const string SettingsFile = ".qwen/settings.json";

    private static readonly string[] SkillsOfTheCopy = [".claude", "skills"];

    private readonly QwenLaunch _withoutSkills = new QwenLaunch();

    public string Program => _withoutSkills.Program;

    public ProcessRequest Prepare(SessionRequest request, string homeFolder)
    {
        StartWithAnEmptyHome(homeFolder);
        ProcessRequest command = _withoutSkills.Prepare(request, homeFolder);
        ChangeSettings(Path.Combine(homeFolder, SettingsFile));
        CopySkills(request.Folder, homeFolder);
        ProcessRequest skilled = command with { Arguments = AllowSkillTool(command.Arguments) };
        return SubagentSupport.TurnOnIfContinuous(skilled, request, homeFolder);
    }

    public RequestCap LimitRequests(SessionRequest request) => _withoutSkills.LimitRequests(request);

    public WrapperResult Read(ProcessOutcome process) => _withoutSkills.Read(process);

    private static void StartWithAnEmptyHome(string homeFolder)
    {
        DirectoryInfo home = new DirectoryInfo(homeFolder);
        if (home.LinkTarget is not null)
        {
            home.Delete();
        }

        home.Create();
        TemporaryFolder.Empty(home.FullName);
    }

    private static void ChangeSettings(string path)
    {
        JsonObject settings = JsonNode.Parse(File.ReadAllText(path))?.AsObject()
            ?? throw new InvalidOperationException($"No settings in {path}.");
        settings["skills"] = new JsonObject { ["disabledLevels"] = new JsonArray("bundled") };

        // "*" alone leaves on `channel_loop`, a server that comes with Qwen Code.
        settings["mcp"] = new JsonObject { ["excluded"] = new JsonArray("*", "channel_loop") };
        File.WriteAllText(path, settings.ToJsonString());
    }

    private static string[] AllowSkillTool(IReadOnlyList<string> arguments) =>
    [
        .. arguments.Select((argument, index) => index > 0 && arguments[index - 1] == ExcludeSwitch
            ? string.Join(',', argument.Split(',').Where(tool => tool != SkillTool))
            : argument),
    ];

    private static void CopySkills(string copy, string homeFolder)
    {
        DirectoryInfo source = new DirectoryInfo(copy);
        foreach (string part in SkillsOfTheCopy)
        {
            source = new DirectoryInfo(Path.Combine(source.FullName, part));
            if (!source.Exists || FileSystemEntries.IsLink(source.Attributes))
            {
                return;
            }
        }

        CopyPlainFiles(source, Path.Combine(homeFolder, ".agents", "skills"));
    }

    private static void CopyPlainFiles(DirectoryInfo source, string target)
    {
        Directory.CreateDirectory(target);
        foreach (FileSystemInfo entry in source.EnumerateFileSystemInfos()
            .Where(entry => !FileSystemEntries.IsLink(entry.Attributes)))
        {
            string copied = Path.Combine(target, entry.Name);
            if (entry is DirectoryInfo folder)
            {
                CopyPlainFiles(folder, copied);
            }
            else
            {
                File.Copy(entry.FullName, copied);
            }
        }
    }
}
