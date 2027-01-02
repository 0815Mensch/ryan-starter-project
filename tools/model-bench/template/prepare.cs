#:project ../ModelBench/ModelBench.csproj
#:property PublishAot=false
#:property RestoreLockedMode=true
using System.Collections;
using System.Formats.Tar;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Sessions;

namespace Tools;

internal static partial class Prepare
{
    private const int FailedExitCode = 1;

    private const int WrongCallExitCode = 2;

    private const string Usage =
        """
        Call: dotnet run tools/model-bench/template/prepare.cs -- <image@sha256:...> <SHA-512 of the .NET SDK>
        The image is docker.io/sbx/shell with the digest shown at https://hub.docker.com/r/sbx/shell/tags
        The SHA-512 is the one of the SDK that global.json names, for Linux x64, binaries. It is shown at
        https://dotnet.microsoft.com/download/dotnet when its download starts.
        """;

    public static async Task<int> Main(string[] arguments)
    {
        if (arguments is not [string systemImage, string sdkSha512]
            || !PinnedImage().IsMatch(systemImage)
            || !Sha512().IsMatch(sdkSha512))
        {
            Console.WriteLine(Usage);
            return WrongCallExitCode;
        }

        try
        {
            await PrepareTemplateAsync(new Pins(systemImage, sdkSha512));
            return 0;
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException)
        {
            Console.WriteLine($"No template was made: {exception.Message}");
            return FailedExitCode;
        }
    }

    private static async Task PrepareTemplateAsync(Pins pins)
    {
        Dictionary<string, string> environment = Environment
            .GetEnvironmentVariables()
            .Cast<DictionaryEntry>()
            .ToDictionary(variable => $"{variable.Key}", variable => $"{variable.Value}", StringComparer.Ordinal);
        RepositoryFiles files = new RepositoryFiles(Git
            .Run(Environment.CurrentDirectory, new Dictionary<string, string>(), "rev-parse", "--show-toplevel")
            .Trim());
        SandboxProgram program = new SandboxProgram(SandboxProgram.UsualName, environment);
        TemplateManifest manifest = await new TemplateBuild(program, files, pins).RunAsync();
        string manifestFile = Template.LocateManifest(files);
        manifest.Write(manifestFile);
        Console.WriteLine($"Saved {manifest.Name}, described in {manifestFile}");
    }

    [GeneratedRegex("^[^ ]+@sha256:[0-9a-f]{64}$")]
    private static partial Regex PinnedImage();

    [GeneratedRegex("^[0-9a-fA-F]{128}$")]
    private static partial Regex Sha512();
}

internal sealed record Pins(string SystemImage, string SdkSha512);

internal sealed class TemplateBuild(SandboxProgram program, RepositoryFiles files, Pins pins)
{
    private const string NodeVersion = "22.24.0";

    private const string NodeSha256 = "041b90ba23e6cdf953295aa9eb437e4eba1e161eb492d52b63c1860ae428a463";

    private const string WrapperFolder = "/usr/local/share/wrappers";

    private const string VersionCheckHome = "/tmp/version-check";

    private const string ListPackages =
        "cd ~/.nuget/packages && find . -mindepth 2 -maxdepth 2 -type d -printf '%P\\n'";

    private static readonly TimeSpan StepLimit = TimeSpan.FromMinutes(30);

    private static readonly string[] DownloadHosts =
    [
        "builds.dotnet.microsoft.com:443",
        "nodejs.org:443",
        "registry.npmjs.org:443",
        "api.nuget.org:443",
        "deb.debian.org:80",
        "dhi.io:80",
    ];

    private static readonly WrapperPackage[] Wrappers =
    [
        new WrapperPackage(Name: "@anthropic-ai/claude-code", Command: "claude", HasInstallScript: true),
        new WrapperPackage(Name: "opencode-ai", Command: "opencode", HasInstallScript: true),
        new WrapperPackage(Name: "@openai/codex", Command: "codex", HasInstallScript: false),
        new WrapperPackage(Name: "@earendil-works/pi-coding-agent", Command: "pi", HasInstallScript: false),
        new WrapperPackage(Name: "@qwen-code/qwen-code", Command: "qwen", HasInstallScript: false),
        new WrapperPackage(
            Name: "@aaif/goose-binary-linux-x64",
            Command: "goose-binary-linux-x64",
            HasInstallScript: false),
    ];

    private readonly string _sandbox = $"modelbench-template-{Guid.NewGuid():N}";

    private readonly List<string> _rulesLeft = [];

    public async Task<TemplateManifest> RunAsync()
    {
        if (await program.FindObstacleAsync() is { Length: > 0 } obstacle)
        {
            throw new InvalidOperationException(obstacle);
        }

        using TemporaryFolder shared = TemporaryFolder.Create("template");
        ExportRepository(shared.Path);
        string[] create =
        [
            "create", "shell", shared.Path,
            "--name", _sandbox, "--template", pins.SystemImage,
            "--skills", "off", "--static-mcp", "none",
        ];
        SandboxRecords.Add(shared.Path, _sandbox);
        ProcessOutcome creation = await StartAsync(create);
        try
        {
            ReadOutput(create, creation);
            TemplateManifest manifest = await InstallWithRulesAsync(shared.Path);
            await CallAsync("stop", _sandbox);
            await CallAsync("template", "save", _sandbox, manifest.Name);
            return manifest;
        }
        finally
        {
            await RemoveSandboxAsync(shared.Path, creation);
        }
    }

    private async Task RemoveSandboxAsync(string shared, ProcessOutcome creation)
    {
        ProcessOutcome removal = await program.RemoveSandboxAsync(_sandbox);
        bool wasNeverMade = creation is NotStarted or Finished { ExitCode: not 0 };
        if (wasNeverMade || SandboxProgram.IsRemoved(removal))
        {
            SandboxRecords.Delete(shared, _sandbox);
            return;
        }

        Console.WriteLine(SandboxRecords.Describe(shared, _sandbox, SandboxProgram.Describe(removal)));
    }

    private void ExportRepository(string folder)
    {
        using TemporaryFolder archiveFolder = TemporaryFolder.Create("template-archive");
        string archive = Path.Combine(archiveFolder.Path, "repository.tar");
        Git.Run(files.Root, new Dictionary<string, string>(), "archive", $"--output={archive}", "HEAD");
        TarFile.ExtractToDirectory(archive, folder, overwriteFiles: false);
    }

    private async Task<TemplateManifest> InstallWithRulesAsync(string shared)
    {
        TemplateManifest manifest;
        try
        {
            foreach (string host in DownloadHosts)
            {
                _rulesLeft.Add(host);
                await CallAsync("policy", "allow", "network", host, "--sandbox", _sandbox);
            }

            manifest = await InstallAsync(shared);
        }
        finally
        {
            foreach (string host in DownloadHosts.Where(_rulesLeft.Contains))
            {
                await RemoveRuleAsync(host);
            }
        }

        return _rulesLeft.Count == 0
            ? manifest
            : throw new InvalidOperationException($"Rules were left: {string.Join(", ", _rulesLeft)}");
    }

    private async Task RemoveRuleAsync(string host)
    {
        string[] call = ["policy", "rm", "network", "--sandbox", _sandbox, "--resource", host, "--force"];
        if (await program.RunAsync(call) is Finished { ExitCode: 0 })
        {
            _rulesLeft.Remove(host);
            return;
        }

        Console.WriteLine($"Not removed, do it by hand: sbx {string.Join(' ', call)}");
    }

    private async Task<TemplateManifest> InstallAsync(string shared)
    {
        string wrapperLock = Path.Combine(shared, "tools", "model-bench", "template");
        Dictionary<string, string> versions = ReadWrapperVersions(Path.Combine(wrapperLock, "package.json"));
        await InstallSystemAsync();
        await InstallWrappersAsync(wrapperLock);
        foreach (KeyValuePair<string, string> wrapper in versions)
        {
            await CheckVersionAsync(command: wrapper.Key, version: wrapper.Value);
        }

        await RunInsideAsync($"rm -rf {VersionCheckHome}");
        foreach (string project in ListProjectsAndScripts(shared))
        {
            await RunInsideAsync(
                "cd \"$0\" && dotnet restore \"$1\" --locked-mode",
                DockerSandbox.LocateInside(Path.GetFullPath(Path.Combine(project, ".."))),
                Path.GetFileName(project));
        }

        string sdkVersion = await RunInsideAsync("cd \"$0\" && dotnet --version", DockerSandbox.LocateInside(shared));
        string packages = await RunInsideAsync(ListPackages);
        string time = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        return new TemplateManifest(
            Name: $"modelbench:{time}",
            SystemImage: pins.SystemImage,
            SdkVersion: sdkVersion.Trim(),
            Packages:
            [
                .. packages.Split('\n', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal),
            ],
            WrapperVersions: versions);
    }

    private static Dictionary<string, string> ReadWrapperVersions(string packageFile)
    {
        using JsonDocument package = JsonDocument.Parse(File.ReadAllText(packageFile));
        JsonElement versions = package.RootElement.GetProperty("dependencies");
        return Wrappers.ToDictionary(
            wrapper => wrapper.Command,
            wrapper => $"{versions.GetProperty(wrapper.Name)}",
            StringComparer.Ordinal);
    }

    private async Task InstallSystemAsync()
    {
        string sdk = ReadSdkVersion();
        await RunInsideAsync(
            "sudo -E apt-get update && sudo -E apt-get install -y --no-install-recommends libicu76");
        await RunInsideAsync("sudo mkdir -p /usr/local/share/dotnet");
        await UnpackAsync(
            address: $"https://builds.dotnet.microsoft.com/dotnet/Sdk/{sdk}/dotnet-sdk-{sdk}-linux-x64.tar.gz",
            check: $"sha512sum --check <<< '{pins.SdkSha512}  /tmp/download'",
            tarOptions: "-C /usr/local/share/dotnet");
        await RunInsideAsync("sudo ln -sf /usr/local/share/dotnet/dotnet /usr/local/bin/dotnet");
        await UnpackAsync(
            address: $"https://nodejs.org/dist/v{NodeVersion}/node-v{NodeVersion}-linux-x64.tar.gz",
            check: $"sha256sum --check <<< '{NodeSha256}  /tmp/download'",
            tarOptions: "-C /usr/local --strip-components=1");
    }

    private Task<string> UnpackAsync(string address, string check, string tarOptions) =>
        RunInsideAsync(
            $"""
            curl -fsSL -o /tmp/download {address}
            {check}
            sudo tar -xzf /tmp/download {tarOptions}
            rm /tmp/download
            """);

    private async Task InstallWrappersAsync(string wrapperLock)
    {
        string withInstallScript = string.Join(
            ' ',
            Wrappers.Where(wrapper => wrapper.HasInstallScript).Select(wrapper => wrapper.Name));
        await RunInsideAsync(
            $"""
            sudo install -d -o "$(id -u)" {WrapperFolder}
            cp "$0/package.json" "$0/package-lock.json" {WrapperFolder}
            cd {WrapperFolder}
            npm ci --ignore-scripts --no-audit --no-fund
            npm rebuild {withInstallScript}
            """,
            DockerSandbox.LocateInside(wrapperLock));
        string commands = string.Join(
            ' ',
            Wrappers.Select(wrapper => $"{WrapperFolder}/node_modules/.bin/{wrapper.Command}"));
        await RunInsideAsync($"sudo ln -sf {commands} /usr/local/bin");
    }

    private string ReadSdkVersion()
    {
        using JsonDocument settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(files.Root, "global.json")));
        return settings.RootElement.GetProperty("sdk").GetProperty("version").GetString()
            ?? throw new InvalidOperationException("global.json names no SDK.");
    }

    private async Task CheckVersionAsync(string command, string version)
    {
        // A wrapper leaves files in the home it is started with, and the template would carry them.
        string answer = await RunInsideAsync(
            $"mkdir -p {VersionCheckHome} && HOME={VersionCheckHome} {command} --version");
        if (!answer.Contains(version, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{command} is not {version}: {answer.Trim()}");
        }
    }

    private static IEnumerable<string> ListProjectsAndScripts(string folder) =>
        Directory.EnumerateFiles(folder, "*.csproj", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories).Where(IsScript))
            .Order(StringComparer.Ordinal);

    private static bool IsScript(string file) =>
        File.ReadLines(file).FirstOrDefault("").StartsWith("#:", StringComparison.Ordinal);

    private Task<string> RunInsideAsync(string script, params string[] arguments) =>
        CallAsync(
        [
            "exec", _sandbox, "bash", "-euo", "pipefail", "-c", script.ReplaceLineEndings("\n"),
            .. arguments,
        ]);

    private async Task<string> CallAsync(params string[] arguments) =>
        ReadOutput(arguments, await StartAsync(arguments));

    private Task<ProcessOutcome> StartAsync(string[] arguments)
    {
        Console.WriteLine($"sbx {string.Join(' ', arguments)}");
        return program.RunAsync(arguments, StepLimit);
    }

    private static string ReadOutput(string[] arguments, ProcessOutcome outcome)
    {
        string end = outcome is TimedOut ? "did not end in time" : "failed";
        return outcome is Finished { ExitCode: 0 }
            ? outcome.Output
            : throw new InvalidOperationException(
                $"sbx {arguments[0]} {end}: {outcome.Output}{outcome.Errors}");
    }

    private sealed record WrapperPackage(string Name, string Command, bool HasInstallScript);
}
