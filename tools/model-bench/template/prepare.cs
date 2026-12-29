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

    public static async Task<int> Main(string[] arguments)
    {
        if (arguments is not [string systemImage] || !PinnedImage().IsMatch(systemImage))
        {
            Console.WriteLine(
                "Call: dotnet run tools/model-bench/template/prepare.cs -- <image@sha256:...>\n"
                + "The image is docker.io/sbx/shell with the digest shown at https://hub.docker.com/r/sbx/shell/tags");
            return WrongCallExitCode;
        }

        Dictionary<string, string> environment = Environment
            .GetEnvironmentVariables()
            .Cast<DictionaryEntry>()
            .ToDictionary(variable => $"{variable.Key}", variable => $"{variable.Value}", StringComparer.Ordinal);
        try
        {
            RepositoryFiles files = new RepositoryFiles(Git
                .Run(Environment.CurrentDirectory, new Dictionary<string, string>(), "rev-parse", "--show-toplevel")
                .Trim());
            SandboxProgram program = new SandboxProgram(SandboxProgram.UsualName, environment);
            TemplateManifest manifest = await new TemplateBuild(program, files, systemImage).RunAsync();
            string manifestFile = Template.LocateManifest(files);
            manifest.Write(manifestFile);
            Console.WriteLine($"Saved {manifest.Name}, described in {manifestFile}");
            return 0;
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException)
        {
            Console.WriteLine($"No template was made: {exception.Message}");
            return FailedExitCode;
        }
    }

    [GeneratedRegex("^[^ ]+@sha256:[0-9a-f]{64}$")]
    private static partial Regex PinnedImage();
}

internal sealed class TemplateBuild(SandboxProgram program, RepositoryFiles files, string systemImage)
{
    private const string NodeVersion = "22.24.0";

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
        new WrapperPackage(Name: "@anthropic-ai/claude-code", Version: "2.1.358", Command: "claude"),
        new WrapperPackage(Name: "opencode-ai", Version: "1.19.6", Command: "opencode"),
        new WrapperPackage(Name: "@openai/codex", Version: "0.180.0", Command: "codex"),
        new WrapperPackage(Name: "@earendil-works/pi-coding-agent", Version: "1.12.0", Command: "pi"),
        new WrapperPackage(Name: "@qwen-code/qwen-code", Version: "0.32.0", Command: "qwen"),
        new WrapperPackage(
            Name: "@aaif/goose-binary-linux-x64",
            Version: "1.64.0",
            Command: "goose-binary-linux-x64"),
    ];

    private readonly string _sandbox = $"modelbench-template-{Guid.NewGuid():N}";

    private readonly List<string> _rulesLeft = [];

    public async Task<TemplateManifest> RunAsync()
    {
        if (await program.IsDaemonStoppedAsync())
        {
            throw new InvalidOperationException(SandboxProgram.HowToStartDaemon);
        }

        using TemporaryFolder shared = TemporaryFolder.Create("template");
        ExportRepository(shared.Path);
        try
        {
            await CallAsync(
                "create", "shell", shared.Path,
                "--name", _sandbox,
                "--template", systemImage,
                "--skills", "off",
                "--static-mcp", "none");
            TemplateManifest manifest = await InstallWithRulesAsync(shared.Path);
            await CallAsync("stop", _sandbox);
            await CallAsync("template", "save", _sandbox, manifest.Name);
            return manifest;
        }
        finally
        {
            if (await program.RemoveSandboxAsync(_sandbox) is not Finished { ExitCode: 0 })
            {
                Console.WriteLine($"Not removed, do it by hand: sbx rm {_sandbox} --force");
            }
        }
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
        await InstallProgramsAsync();
        foreach (WrapperPackage wrapper in Wrappers)
        {
            await CheckVersionAsync(wrapper);
        }

        await RunInsideAsync($"rm -rf {VersionCheckHome}");
        foreach (string project in ListProjectsAndScripts(shared))
        {
            await RunInsideAsync(
                $"cd \"$0\" && dotnet restore \"$1\" --locked-mode",
                DockerSandbox.LocateInside(Path.GetFullPath(Path.Combine(project, ".."))),
                Path.GetFileName(project));
        }

        string sdkVersion = await RunInsideAsync("cd \"$0\" && dotnet --version", DockerSandbox.LocateInside(shared));
        string packages = await RunInsideAsync(ListPackages);
        string time = DateTimeOffset.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        return new TemplateManifest(
            Name: $"modelbench:{time}",
            SystemImage: systemImage,
            SdkVersion: sdkVersion.Trim(),
            Packages:
            [
                .. packages.Split('\n', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal),
            ],
            WrapperVersions: Wrappers.ToDictionary(wrapper => wrapper.Command, wrapper => wrapper.Version));
    }

    private async Task InstallProgramsAsync()
    {
        string sdk = ReadSdkVersion();
        await RunInsideAsync(
            "sudo -E apt-get update && sudo -E apt-get install -y --no-install-recommends libicu76");
        await RunInsideAsync(
            $"""
            sudo mkdir -p /usr/local/share/dotnet
            curl -fsSL https://builds.dotnet.microsoft.com/dotnet/Sdk/{sdk}/dotnet-sdk-{sdk}-linux-x64.tar.gz \
              | sudo tar -xz -C /usr/local/share/dotnet
            sudo ln -sf /usr/local/share/dotnet/dotnet /usr/local/bin/dotnet
            curl -fsSL https://nodejs.org/dist/v{NodeVersion}/node-v{NodeVersion}-linux-x64.tar.gz \
              | sudo tar -xz -C /usr/local --strip-components=1
            """);
        // Without its install script, OpenCode answers as an empty placeholder.
        string packages = string.Join(' ', Wrappers.Select(wrapper => $"{wrapper.Name}@{wrapper.Version}"));
        await RunInsideAsync($"npm install --global --ignore-scripts=false {packages}");
    }

    private string ReadSdkVersion()
    {
        using JsonDocument settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(files.Root, "global.json")));
        return settings.RootElement.GetProperty("sdk").GetProperty("version").GetString()
            ?? throw new InvalidOperationException("global.json names no SDK.");
    }

    private async Task CheckVersionAsync(WrapperPackage wrapper)
    {
        // A wrapper leaves files in the home it is started with, and the template would carry them.
        string answer = await RunInsideAsync(
            $"mkdir -p {VersionCheckHome} && HOME={VersionCheckHome} {wrapper.Command} --version");
        if (!answer.Contains(wrapper.Version, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"{wrapper.Command} is not {wrapper.Version}: {answer.Trim()}");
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

    private async Task<string> CallAsync(params string[] arguments)
    {
        Console.WriteLine($"sbx {string.Join(' ', arguments)}");
        ProcessOutcome outcome = await program.RunAsync(arguments, StepLimit);
        string end = outcome is TimedOut ? "did not end in time" : "failed";
        return outcome is Finished { ExitCode: 0 }
            ? outcome.Output
            : throw new InvalidOperationException(
                $"sbx {arguments[0]} {end}: {outcome.Output}{outcome.Errors}");
    }

    private sealed record WrapperPackage(string Name, string Version, string Command);
}
