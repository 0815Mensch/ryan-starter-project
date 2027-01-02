using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class TemplateTests : IDisposable
{
    private const string AllVersions = "2.1.358 1.19.6 0.180.0 1.12.0 0.32.0 1.64.0";

    private const string Oak = "0a0a0a0a0a0a0a0a0a0a0a0a0a0a0a0a";

    private const string Image = $"docker.io/sbx/shell@sha256:{Oak}{Oak}";

    private const string SdkHash = Oak + Oak + Oak + Oak;

    private static readonly Lazy<Task<Finished>> Build =
        new Lazy<Task<Finished>>(() => StartDotnetAsync(UserEnvironment.Read(), LocateTests(), "build", ScriptFile));

    private static readonly TemplateManifest Manifest = new TemplateManifest(
        Name: "modelbench:oak",
        SystemImage: Image,
        SdkVersion: "10.0.100",
        Packages: ["meziantou.analyzer/3.0.362", "xunit.v3/4.0.4"],
        WrapperVersions: new Dictionary<string, string> { ["codex"] = "0.180.0" });

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-template");

    private static string TemplateFolder => Path.GetFullPath(Path.Combine(LocateTests(), "../template"));

    private static string ScriptFile => Path.Combine(TemplateFolder, "prepare.cs");

    private RepositoryFiles Files => new RepositoryFiles(_folder.Path);

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Assert_the_manifest_is_read_back_equal()
    {
        string file = Path.Combine(_folder.Path, "results", "template.json");
        Manifest.Write(file);

        Assert.Equivalent(Manifest, TemplateManifest.Read(file), strict: true);
        Assert.Equal(new Template("modelbench:oak", Manifest.ComputeBuildId()), Template.Read(file));
    }

    [Fact]
    public void Assert_a_missing_manifest_says_to_prepare_the_template()
    {
        InvalidOperationException missing = Assert.Throws<InvalidOperationException>(
            () => Template.Read(Path.Combine(_folder.Path, "template.json")));

        Assert.Contains(Template.HowToPrepare, missing.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_build_id_ignores_wrapper_versions_and_the_name()
    {
        TemplateManifest rebuilt = Manifest with
        {
            Name = "modelbench:birch",
            Packages = [.. Manifest.Packages.Reverse()],
            WrapperVersions = new Dictionary<string, string> { ["codex"] = "0.181.0" },
        };

        Assert.Equal(Manifest.ComputeBuildId(), rebuilt.ComputeBuildId());
    }

    [Fact]
    public void Assert_the_build_id_changes_with_image_sdk_and_packages()
    {
        TemplateManifest[] others =
        [
            Manifest with { SystemImage = "docker.io/sbx/shell@sha256:b" },
            Manifest with { SdkVersion = "10.0.200" },
            Manifest with { Packages = ["xunit.v3/4.0.4"] },
        ];

        Assert.DoesNotContain(Manifest.ComputeBuildId(), others.Select(other => other.ComputeBuildId()));
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_the_template_script_saves_a_template_without_its_rules()
    {
        using MockSbx sbx = CreateSbxOrSkip();

        Finished run = await RunScriptAsync(sbx, Image, SdkHash);

        Assert.True(run.ExitCode == 0, run.Output + run.Errors);
        TemplateManifest manifest = TemplateManifest.Read(Template.LocateManifest(Files));
        Assert.Equal(Image, manifest.SystemImage);
        Assert.Equal([MockSbx.PackageOfTheTemplate], manifest.Packages);
        Assert.Equal("1.19.6", manifest.WrapperVersions["opencode"]);
        AssertRulesAreRemovedBefore(sbx, "template save");
        Assert.Contains(sbx.Calls, call => call.EndsWith($" {manifest.Name}", StringComparison.Ordinal));
        Assert.EndsWith("--force", sbx.Calls[^1], StringComparison.Ordinal);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_the_sandbox_of_the_template_cannot_reach_the_model_proxy()
    {
        using MockSbx sbx = CreateSbxOrSkip();

        await RunScriptAsync(sbx, Image, SdkHash);

        string creation = Assert.Single(sbx.Calls, call => call.StartsWith("create", StringComparison.Ordinal));
        Assert.Contains("--deny-network localhost:11500", creation, StringComparison.Ordinal);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_what_an_install_script_adds_to_the_shared_folder_is_not_read()
    {
        using MockSbx sbx = CreateSbxOrSkip();
        sbx.PlantProjectDuringInstall();

        Finished run = await RunScriptAsync(sbx, Image, SdkHash);

        Assert.True(run.ExitCode == 0, run.Output + run.Errors);
        Assert.Contains(sbx.Calls, call => call.EndsWith(" Toolshed.csproj", StringComparison.Ordinal));
        Assert.DoesNotContain(sbx.Calls, call => call.Contains(MockSbx.PlantedProject, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("npm ci")]
    [InlineData("policy allow network nodejs.org:443")]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_the_template_script_removes_its_allow_rules_after_a_failed_step(string failing)
    {
        using MockSbx sbx = CreateSbxOrSkip();
        sbx.Refuse(failing, exitCode: 1);

        Finished run = await RunScriptAsync(sbx, Image, SdkHash);

        AssertNoTemplate(run, sbx, $"refused: {failing}");
        AssertRulesAreRemovedBefore(sbx, "rm modelbench-template-");
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_a_rule_that_stays_is_named_and_the_others_are_removed()
    {
        using MockSbx sbx = CreateSbxOrSkip();
        sbx.Refuse("--resource nodejs.org:443", exitCode: 1);

        Finished run = await RunScriptAsync(sbx, Image, SdkHash);

        AssertNoTemplate(run, sbx, "Rules were left: nodejs.org:443");
        AssertRulesAreRemovedBefore(sbx, "rm modelbench-template-");
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_a_wrapper_of_another_version_makes_no_template()
    {
        using MockSbx sbx = CreateSbxOrSkip();
        sbx.AnswerVersions(AllVersions.Replace("1.19.6", "placeholder", StringComparison.Ordinal));

        AssertNoTemplate(await RunScriptAsync(sbx, Image, SdkHash), sbx, "opencode is not 1.19.6");
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_an_open_setting_stops_the_template_script_before_it_makes_a_sandbox()
    {
        using MockSbx sbx = CreateSbxOrSkip();
        sbx.Set(SandboxSettings.SshAgent, "true");

        Finished run = await RunScriptAsync(sbx, Image, SdkHash);

        AssertNoTemplate(run, sbx, $"sbx settings set {SandboxSettings.SshAgent} false");
        Assert.DoesNotContain(sbx.Calls, call => call.StartsWith("create", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("docker.io/sbx/shell:latest", SdkHash)]
    [InlineData(Image, "10.0.100")]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_a_download_without_a_hash_is_refused(string image, string sdkHash)
    {
        using MockSbx sbx = CreateSbxOrSkip();

        Finished run = await RunScriptAsync(sbx, image, sdkHash);

        Assert.Equal(2, run.ExitCode);
        Assert.Empty(sbx.Calls);
    }

    private static async Task<Finished> StartDotnetAsync(
        Dictionary<string, string> environment,
        string folder,
        params string[] arguments)
    {
        BuildServers.TurnOff(environment);
        return Assert.IsType<Finished>(await ProcessRunner.RunAsync(new ProcessRequest(
            FileName: "dotnet",
            Arguments: arguments,
            Environment: environment,
            Folder: folder,
            Input: "",
            TimeLimit: TimeSpan.FromMinutes(5))));
    }

    private static string LocateTests([CallerFilePath] string file = "") =>
        Path.GetFullPath(Path.Combine(file, ".."));

    [UnsupportedOSPlatform("windows")]
    private static MockSbx CreateSbxOrSkip()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock sbx is a shell script.");
        MockSbx sbx = new MockSbx();
        sbx.AnswerVersions(AllVersions);
        return sbx;
    }

    private static void AssertRulesAreRemovedBefore(MockSbx sbx, string laterCall)
    {
        string[] calls = [.. sbx.Calls];
        string[] allowed = [.. ListHosts(calls, "policy allow network ", position: 3)];
        string[] removed = [.. ListHosts(calls, "policy rm network ", position: 6)];
        Assert.NotEmpty(allowed);
        Assert.Equal(allowed, removed);
        int lastRemoval = Array.FindLastIndex(calls, call => call.StartsWith("policy rm", StringComparison.Ordinal));
        int later = Array.FindIndex(calls, call => call.StartsWith(laterCall, StringComparison.Ordinal));
        Assert.True(lastRemoval < later, string.Join('\n', calls));
    }

    private static IEnumerable<string> ListHosts(string[] calls, string start, int position) =>
        calls.Where(call => call.StartsWith(start, StringComparison.Ordinal)).Select(call => call.Split(' ')[position]);

    private void AssertNoTemplate(Finished run, MockSbx sbx, string reason)
    {
        Assert.Equal(1, run.ExitCode);
        Assert.Contains(reason, run.Output, StringComparison.Ordinal);
        Assert.DoesNotContain(sbx.Calls, call => call.StartsWith("template save", StringComparison.Ordinal));
        Assert.False(File.Exists(Template.LocateManifest(Files)));
    }

    private async Task<Finished> RunScriptAsync(MockSbx sbx, string image, string sdkHash)
    {
        Finished build = await Build.Value;
        Assert.True(build.ExitCode == 0, build.Output);
        CommitRepository();
        Dictionary<string, string> environment = UserEnvironment.Read();
        environment["PATH"] = $"{sbx.ProgramFolder}{Path.PathSeparator}{environment["PATH"]}";
        return await StartDotnetAsync(environment, _folder.Path, "run", "--no-build", ScriptFile, "--", image, sdkHash);
    }

    private void CommitRepository()
    {
        MockTemplateFiles.Write(Files);
        TestFile.Write(
            Path.Combine(_folder.Path, "global.json"),
            """{ "sdk": { "version": "10.0.100", "rollForward": "latestFeature" } }""");
        string wrappers = Path.Combine(_folder.Path, "tools", "model-bench", "template", "package.json");
        TestFile.Write(wrappers, File.ReadAllText(Path.Combine(TemplateFolder, "package.json")));
        IReadOnlyDictionary<string, string> bench = Git.CreateBenchEnvironment(_folder);
        Git.Run(_folder.Path, bench, "init", "--quiet");
        Git.Run(_folder.Path, bench, "add", "--all");
        Git.Run(_folder.Path, bench, "commit", "--quiet", "--message", "Start");
    }
}
