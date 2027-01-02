using System.Text.Json.Nodes;
using ModelBench.Local;
using ModelBench.Sessions.Wrappers.Subagents;

namespace ModelBench.Sessions.Wrappers.Skills;

// OpenCodeLaunch stays as it is: a change there outdates the stored results without skills.
public sealed class OpenCodeSkillsLaunch : IWrapperLaunch
{
    private const string ConfigFile = "opencode.json";

    private const string SkillTool = "skill";

    private const string BundledSkill = "customize-opencode";

    private const string InstructionsSwitch = "OPENCODE_DISABLE_CLAUDE_CODE";

    private readonly OpenCodeLaunch _withoutSkills = new OpenCodeLaunch();

    public string Program => _withoutSkills.Program;

    public ProcessRequest Prepare(SessionRequest request, string homeFolder)
    {
        ProcessRequest command = _withoutSkills.Prepare(request, homeFolder);
        TurnOnSkillTool(homeFolder);
        ProcessRequest skilled = command with
        {
            Environment = command.Environment
                .Where(variable => variable.Key != InstructionsSwitch)
                .ToDictionary(),
        };
        return SubagentSupport.TurnOnIfContinuous(skilled, request, homeFolder);
    }

    public RequestCap LimitRequests(SessionRequest request) => _withoutSkills.LimitRequests(request);

    public WrapperResult Read(ProcessOutcome process) => _withoutSkills.Read(process);

    private static void TurnOnSkillTool(string homeFolder)
    {
        string configPath = Path.Combine(homeFolder, ConfigFile);
        JsonObject config = JsonNode.Parse(File.ReadAllText(configPath))?.AsObject()
            ?? throw new InvalidOperationException($"No settings in {configPath}.");
        config["tools"]?.AsObject().Remove(SkillTool);
        config["permission"] = new JsonObject
        {
            [SkillTool] = new JsonObject { ["*"] = "allow", [BundledSkill] = "deny" },
        };
        HomeFolder.WriteNew(homeFolder, new HomeFile(ConfigFile, config.ToJsonString()));
    }
}
