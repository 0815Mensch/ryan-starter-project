using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sessions.Wrappers.Subagents;

namespace ModelBench.Sessions.Wrappers.Skills;

// PiLaunch stays as it is: a change there outdates the stored results without skills.
public sealed class PiSkillsLaunch : IWrapperLaunch
{
    private const string NoProjectFiles = "--no-approve";

    private static readonly string[] SwitchesLeftOut = ["--no-context-files", "--no-skills"];

    private readonly PiLaunch _withoutSkills = new PiLaunch();

    public string Program => _withoutSkills.Program;

    public ProcessRequest Prepare(SessionRequest request, string homeFolder)
    {
        TemporaryFolder.Empty(homeFolder);
        CopySkills(copy: request.Folder, homeFolder);
        ProcessRequest command = _withoutSkills.Prepare(request, homeFolder);
        ProcessRequest skilled = command with
        {
            Arguments =
            [
                .. command.Arguments.Where(argument => !SwitchesLeftOut.Contains(argument)),
                NoProjectFiles,
            ],
        };
        return SubagentSupport.TurnOnIfContinuous(skilled, request, homeFolder);
    }

    public RequestCap LimitRequests(SessionRequest request) => _withoutSkills.LimitRequests(request);

    public WrapperResult Read(ProcessOutcome process) => _withoutSkills.Read(process);

    private static void CopySkills(string copy, string homeFolder)
    {
        DirectoryInfo settings = new DirectoryInfo(Path.Combine(copy, ".claude"));
        DirectoryInfo skills = new DirectoryInfo(Path.Combine(settings.FullName, "skills"));
        if (IsPlainFolder(settings) && IsPlainFolder(skills))
        {
            CopyPlainFiles(skills, Path.Combine(homeFolder, ".agents", "skills"));
        }
    }

    private static void CopyPlainFiles(DirectoryInfo source, string target)
    {
        foreach (FileInfo file in source.EnumerateFiles("*", FileSystemEntries.EveryPlainFile))
        {
            string targetFile = Path.Combine(target, Path.GetRelativePath(source.FullName, file.FullName));
            Directory.CreateDirectory(Path.Combine(targetFile, ".."));
            file.CopyTo(targetFile);
        }
    }

    private static bool IsPlainFolder(DirectoryInfo folder) =>
        folder.Exists && !FileSystemEntries.IsLink(folder.Attributes);
}
