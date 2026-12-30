using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sessions.Wrappers.Subagents;

namespace ModelBench.Sessions.Wrappers.Skills;

// CodexLaunch stays as it is: a change there outdates the stored results without skills.
public sealed class CodexSkillsLaunch : IWrapperLaunch
{
    private static readonly EnumerationOptions EveryPlainFile = new EnumerationOptions
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = false,
        RecurseSubdirectories = true,
    };

    private readonly CodexLaunch _withoutSkills = new CodexLaunch();

    public string Program => _withoutSkills.Program;

    public ProcessRequest Prepare(SessionRequest request, string homeFolder)
    {
        Empty(homeFolder);
        ProcessRequest command = _withoutSkills.Prepare(request, homeFolder);
        CopySkills(request.Folder, homeFolder);
        return SubagentSupport.TurnOnIfContinuous(command, request, homeFolder);
    }

    public RequestCap LimitRequests(SessionRequest request) => _withoutSkills.LimitRequests(request);

    public WrapperResult Read(ProcessOutcome process) => _withoutSkills.Read(process);

    private static void Empty(string homeFolder)
    {
        DirectoryInfo home = new DirectoryInfo(homeFolder);
        home.Delete(recursive: true);
        home.Create();
    }

    private static void CopySkills(string copy, string homeFolder)
    {
        DirectoryInfo settings = new DirectoryInfo(Path.Combine(copy, ".claude"));
        DirectoryInfo skills = new DirectoryInfo(Path.Combine(settings.FullName, "skills"));
        if (!skills.Exists
            || FileSystemEntries.IsLink(settings.Attributes)
            || FileSystemEntries.IsLink(skills.Attributes))
        {
            return;
        }

        foreach (FileInfo skill in skills.EnumerateFiles("*", EveryPlainFile))
        {
            string below = Path.GetRelativePath(skills.FullName, skill.FullName);
            string target = Path.Combine(homeFolder, ".agents", "skills", below);
            Directory.CreateDirectory(Path.Combine(target, ".."));
            skill.CopyTo(target);
        }
    }
}
