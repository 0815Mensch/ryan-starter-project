using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Sessions.Wrappers.Subagents;

namespace ModelBench.Sessions.Wrappers.Skills;

// PiLaunch stays as it is: a change there outdates the stored results without skills.
public sealed class PiSkillsLaunch : IWrapperLaunch
{
    // The copy can hold project files that an earlier session of the same writer wrote.
    private const string NoProjectFiles = "--no-approve";

    private static readonly string[] SwitchesLeftOut = ["--no-context-files", "--no-skills"];

    private readonly PiLaunch _withoutSkills = new PiLaunch();

    public string Program => _withoutSkills.Program;

    public ProcessRequest Prepare(SessionRequest request, string homeFolder)
    {
        MakeFresh(homeFolder);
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

    // A later session of a handoff finds the home as the sandbox of the one before left it, links included.
    private static void MakeFresh(string homeFolder)
    {
        Directory.Delete(homeFolder, recursive: true);
        Directory.CreateDirectory(homeFolder);
    }

    // The copy is as a sandbox left it: a followed link would hand files of the computer to the next one.
    private static void CopySkills(string copy, string homeFolder)
    {
        DirectoryInfo settings = new DirectoryInfo(Path.Combine(copy, ".claude"));
        DirectoryInfo skills = new DirectoryInfo(Path.Combine(settings.FullName, "skills"));
        if (IsPlainFolder(settings) && IsPlainFolder(skills))
        {
            CopyPlainFiles(skills, new DirectoryInfo(Path.Combine(homeFolder, ".agents", "skills")));
        }
    }

    private static void CopyPlainFiles(DirectoryInfo source, DirectoryInfo target)
    {
        target.Create();
        foreach (FileInfo file in source.EnumerateFiles().Where(file => !FileSystemEntries.IsLink(file.Attributes)))
        {
            file.CopyTo(Path.Combine(target.FullName, file.Name));
        }

        foreach (DirectoryInfo folder in source.EnumerateDirectories().Where(IsPlainFolder))
        {
            CopyPlainFiles(folder, new DirectoryInfo(Path.Combine(target.FullName, folder.Name)));
        }
    }

    private static bool IsPlainFolder(DirectoryInfo folder) =>
        folder.Exists && !FileSystemEntries.IsLink(folder.Attributes);
}
