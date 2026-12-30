using ModelBench.Local;
using ModelBench.Sandbox;

namespace ModelBench.Sessions.Wrappers;

public abstract class HomeFolderLaunch : IWrapperLaunch
{
    protected const string Provider = "bench";

    public abstract string Program { get; }

    public ProcessRequest Prepare(SessionRequest request, string homeFolder)
    {
        string homeInside = DockerSandbox.LocateInside(homeFolder);
        WrapperStart start = Start(request, homeInside);
        foreach (HomeFile file in start.Files)
        {
            string path = Path.Combine(homeFolder, file.PathBelowHome);
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? homeFolder);
            File.WriteAllText(path, file.Content);
        }

        Dictionary<string, string> environment = SandboxEnvironment.Create(request, start.Variables);
        environment["HOME"] = homeInside;

        return new ProcessRequest(
            FileName: Program,
            Arguments: start.Arguments,
            Environment: environment,
            Folder: request.Folder,
            Input: request.Prompt,
            TimeLimit: request.TimeLeft);
    }

    public virtual RequestCap LimitRequests(SessionRequest request) => new AtMost(request.TurnsLeft);

    public WrapperResult Read(ProcessOutcome process)
    {
        WrapperReply reply = ReadReply(process.Output);
        return new WrapperResult(Judge(process, reply), reply.SessionId);
    }

    protected abstract WrapperStart Start(SessionRequest request, string homeInside);

    protected abstract WrapperReply ReadReply(string output);

    private SessionOutcome Judge(ProcessOutcome process, WrapperReply reply)
    {
        string errors = $"{reply.Error} {process.Errors.Trim()}".Trim();
        if (process is TimedOut)
        {
            return new Broken($"{Program} did not end before the time was up. {errors}") { IsTimedOut = true };
        }

        return process is Finished { ExitCode: 0 } && reply is { Error: "", FinalText: string text }
            ? new Completed(text)
            : new Broken($"{Program} ended without an answer. {errors}");
    }
}

public sealed record WrapperStart(
    IReadOnlyList<string> Arguments,
    IReadOnlyDictionary<string, string> Variables,
    IReadOnlyList<HomeFile> Files);

public sealed record HomeFile(string PathBelowHome, string Content);

public sealed record WrapperReply(string SessionId, string? FinalText, string Error);
