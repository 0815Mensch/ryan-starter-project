using System.Security.Cryptography;
using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Sandbox;

public sealed record Template(string Name, string BuildId)
{
    public const string HowToPrepare =
        "Prepare the template again: dotnet run tools/model-bench/template/prepare.cs -- <image@sha256:...>";

    private const string ManifestFileName = "template.json";

    private static readonly TimeSpan StartBuildLimit = TimeSpan.FromMinutes(10);

    public static string LocateManifest(RepositoryFiles files) =>
        Path.Combine(files.Root, ResultStore.FolderName, ManifestFileName);

    public static Template Read(string manifestFile)
    {
        if (!File.Exists(manifestFile))
        {
            throw new InvalidOperationException($"There is no sandbox template yet. {HowToPrepare}");
        }

        TemplateManifest manifest = TemplateManifest.Read(manifestFile);
        return new Template(manifest.Name, manifest.ComputeBuildId());
    }

    public static async Task<StartBuild> CheckTicketAsync(Ticket ticket, RepositoryFiles files, IBuildHost host)
    {
        using TemporaryFolder startFolder = TemporaryFolder.Create("start-build");
        Workspace start = Workspace.Create(files, ticket, startFolder);
        BuildRun run = await host.RunAsync(
            start.Root,
            new ProcessRequest(
                FileName: "dotnet",
                Arguments: ["build"],
                Environment: Git.CreateBenchEnvironment(startFolder)
                    .Concat(DotNetSwitches.All)
                    .ToDictionary(StringComparer.Ordinal),
                Folder: start.Root,
                Input: "",
                TimeLimit: StartBuildLimit));
        return run switch
        {
            Grading.Ran { Outcome: Finished { ExitCode: 0 } } => new StartBuilds(),
            Grading.Ran { Outcome: TimedOut } =>
                new StartFails($"It took longer than {StartBuildLimit.TotalMinutes} minutes."),
            Grading.Ran ran => new StartFails(ran.Outcome.Output + ran.Outcome.Errors),
            Grading.Lost lost => throw new InvalidOperationException(lost.Why),
            _ => throw new InvalidOperationException($"Unknown end of a build: {run}"),
        };
    }
}

public abstract record StartBuild
{
    private protected StartBuild()
    {
    }
}

public sealed record StartBuilds : StartBuild;

public sealed record StartFails(string Log) : StartBuild;

public sealed record TemplateManifest(
    string Name,
    string SystemImage,
    string SdkVersion,
    IReadOnlyList<string> Packages,
    IReadOnlyDictionary<string, string> WrapperVersions)
{
    private static readonly JsonSerializerOptions Indented = new JsonSerializerOptions { WriteIndented = true };

    public static TemplateManifest Read(string file) =>
        JsonSerializer.Deserialize<TemplateManifest>(File.ReadAllText(file))
        ?? throw new InvalidOperationException($"{file} is empty. {Template.HowToPrepare}");

    public void Write(string file)
    {
        Directory.CreateDirectory(Path.Combine(file, ".."));
        File.WriteAllText(file, JsonSerializer.Serialize(this, Indented));
    }

    public string ComputeBuildId() =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { SystemImage, SdkVersion, Packages = Packages.Order(StringComparer.Ordinal) })));
}
