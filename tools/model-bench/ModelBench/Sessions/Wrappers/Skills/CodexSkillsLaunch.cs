using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sessions.Wrappers.Subagents;

namespace ModelBench.Sessions.Wrappers.Skills;

// CodexLaunch stays as it is: a change there outdates the stored results without skills.
public sealed class CodexSkillsLaunch : IWrapperLaunch
{
    private readonly CodexLaunch _withoutSkills = new CodexLaunch();

    public string Program => _withoutSkills.Program;

    public ProcessRequest Prepare(SessionRequest request, string homeFolder)
    {
        TemporaryFolder.Empty(homeFolder);
        ProcessRequest command = _withoutSkills.Prepare(request, homeFolder);
        HomeSkills.CopySkills(copy: request.Folder, homeFolder);
        return SubagentSupport.TurnOnIfContinuous(command, request, homeFolder);
    }

    public RequestCap LimitRequests(SessionRequest request) => _withoutSkills.LimitRequests(request);

    public WrapperResult Read(ProcessOutcome process) => _withoutSkills.Read(process);
}
