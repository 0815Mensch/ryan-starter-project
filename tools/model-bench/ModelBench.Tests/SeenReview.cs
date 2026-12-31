using System.Globalization;
using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests;

internal sealed record SeenReview(SessionRequest Request)
{
    public bool HasSkills => Request.Skills == SkillSet.Full;

    public required bool CanBuild { get; init; }

    public required bool HasSkillCopy { get; init; }

    public required IReadOnlyList<string> Files { get; init; }

    public required string[][] FilesOfCommits { get; init; }

    public required int CommitsInOrigin { get; init; }

    public required bool HasUncommittedChange { get; init; }

    public required IReadOnlyList<string> Specs { get; init; }

    public string CheckResult => Files
        .Prepend(Request.Prompt)
        .Select(text => Regex.Match(text, @"build \d+\.", RegexOptions.None, Regex.InfiniteMatchTimeout).Value)
        .First(result => result.Length > 0);

    public static SeenReview Capture(SessionRequest request)
    {
        bool hasOrigin = Directory.Exists(SkillCopy.LocateOrigin(request.WorkFolder));
        return new SeenReview(request)
        {
            CanBuild = GuardScope.Read(request).CanBuild,
            HasSkillCopy = hasOrigin && File.Exists(Path.Combine(request.Folder, "CLAUDE.md")),
            Files =
            [
                .. Directory
                    .GetFiles(request.WorkFolder, "*", SearchOption.AllDirectories)
                    .Select(file => file + "\n" + File.ReadAllText(file)),
            ],
            FilesOfCommits =
            [
                .. RunGit(request, "log", "--format=%x00", "--name-only", "main")
                    .Split('\0', StringSplitOptions.RemoveEmptyEntries)
                    .Select(commit => commit.Split('\n', StringSplitOptions.RemoveEmptyEntries)),
            ],
            CommitsInOrigin = hasOrigin ? CountCommits(request, "origin/main") : 0,
            HasUncommittedChange = RunGit(request, "status", "--porcelain").Length > 0,
            Specs =
            [
                .. Directory
                    .GetFiles(request.Folder, "spec.md", SearchOption.AllDirectories)
                    .Select(File.ReadAllText),
            ],
        };
    }

    private static int CountCommits(SessionRequest request, string branch) =>
        int.Parse(RunGit(request, "rev-list", "--count", branch), CultureInfo.InvariantCulture);

    private static string RunGit(SessionRequest request, params string[] arguments) =>
        Git.Run(request.Folder, request.ExtraEnvironment, arguments);
}
