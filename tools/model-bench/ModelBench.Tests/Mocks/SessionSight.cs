using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal static class SessionSight
{
    public static string ReadAll(SessionRequest request)
    {
        string origin = SkillCopy.LocateOrigin(request.WorkFolder);
        string[] repositories = [.. new[] { request.Folder, origin }.Where(Directory.Exists)];
        IEnumerable<string> files = Directory
            .EnumerateFiles(request.WorkFolder, "*", SearchOption.AllDirectories)
            .Select(File.ReadAllText);
        IEnumerable<string> objects = repositories.Select(repository => Git.Run(
            repository,
            request.ExtraEnvironment,
            "-c",
            "safe.bareRepository=all",
            "cat-file",
            "--batch",
            "--batch-all-objects"));
        return string.Join('\n', [request.Prompt, .. files, .. objects]);
    }
}
