using ModelBench.Local;
using ModelBench.Sandbox;

namespace ModelBench.Sessions.Wrappers;

// A wrapper that reads its settings from files in a home folder made for each session, and prints the
// session when it ends. The runner counts its turns at the proxy.
public abstract class HomeFolderLaunch : IWrapperLaunch
{
    // The name a wrapper gives the proxy among its model providers.
    protected const string Provider = "bench";

    public abstract string Program { get; }

    public ProcessRequest Prepare(SessionRequest request, string homeFolder)
    {
        string home = DockerSandbox.LocateInside(homeFolder);
        WrapperStart start = Start(request, home);
        foreach (HomeFile file in start.Files)
        {
            string path = Path.Combine(homeFolder, file.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? homeFolder);
            File.WriteAllText(path, file.Content);
        }

        Dictionary<string, string> environment = SandboxEnvironment.Create(request);
        environment["HOME"] = home;
        foreach (KeyValuePair<string, string> variable in start.Variables)
        {
            environment[variable.Key] = variable.Value;
        }

        return new ProcessRequest(
            FileName: Program,
            Arguments: start.Arguments,
            Environment: environment,
            Folder: request.Folder,
            Input: request.Prompt,
            TimeLimit: request.TimeLeft);
    }

    public RequestCap LimitRequests(SessionRequest request) => new AtMost(request.TurnsLeft);

    public WrapperResult Read(ProcessOutcome process)
    {
        WrapperReply reply = ReadReply(process.Output);
        return new WrapperResult(Judge(process, reply), reply.SessionId);
    }

    // home is the home folder as the wrapper sees it.
    protected abstract WrapperStart Start(SessionRequest request, string home);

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

// Name is the file's path below the home folder.
public sealed record HomeFile(string Name, string Content);

// FinalText is null when the output does not show that the session came to its end.
public sealed record WrapperReply(string SessionId, string? FinalText, string Error);
