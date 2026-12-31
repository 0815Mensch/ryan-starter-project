using System.Diagnostics;

namespace Starter.Tests;

public sealed class InstallScriptTests : IDisposable
{
    private const string Sdk = "sdk";

    private const string Uv = "uv";

    private const string PipxProgram = "pipx";

    private const string SystemPrograms = "system_programs=/usr/local/bin:/usr/bin";

    private const string AptCalls = "apt-calls";

    private const string PipxCalls = "pipx-calls";

    private const string SdkList = "sdks";

    private const string SdkLine = "10.0.100 [/sdk]";

    private const string FailingTool = """
        #!/bin/sh
        exit 1

        """;

    private const string Dotnet = $$"""
        #!/bin/sh
        [ "$1" != --list-sdks ] || cat "${0%/*}/{{SdkList}}"

        """;

    private const string AptGet = $$"""
        #!/bin/sh
        echo "$*" >> "${0%/*}/{{AptCalls}}"
        case " $* " in
          *" dotnet-sdk-10.0 "*) echo '{{SdkLine}}' > "${0%/*}/{{SdkList}}" ;;
          *" pipx "*) mv "${0%/*}/pipx.installed" "${0%/*}/pipx" ;;
        esac

        """;

    private const string Pipx = $$"""
        #!/bin/sh
        echo "$*" >> "${0%/*}/{{PipxCalls}}"
        mv "${0%/*}/uv.installed" "${0%/*}/uv"

        """;

    private const string Sudo = """
        #!/bin/sh
        while case $1 in --*) : ;; *) false ;; esac; do shift; done
        "$@"

        """;

    private static readonly string[] CommandsOnAFullMachine = ["git", "curl", "xz", Uv];

    private static readonly string[] RealPrograms = ["cat", "dirname", "env", "grep", "mv", "readlink"];

    private readonly string _checkout = Directory.CreateTempSubdirectory("install-").FullName;

    private readonly string _programs;

    private readonly string _userPrograms;

    public InstallScriptTests()
    {
        _programs = Directory.CreateDirectory(Path.Combine(_checkout, "programs")).FullName;
        _userPrograms = Directory.CreateDirectory(Path.Combine(_checkout, "user-programs")).FullName;
    }

    public void Dispose() => Directory.Delete(_checkout, recursive: true);

    [Theory]
    [InlineData("git", "git")]
    [InlineData("curl", "curl")]
    [InlineData("xz", "xz-utils")]
    [InlineData(Sdk, "dotnet-sdk-10.0")]
    [InlineData("git curl xz sdk", "git curl xz-utils dotnet-sdk-10.0")]
    public void Assert_what_is_missing_is_installed_in_one_call(string missing, string packages)
    {
        ProgramRun run = Install(missing.Split(' '));

        Assert.True(run.ExitCode == 0, run.Errors);
        IEnumerable<string> calls = ReadCalls(AptCalls);
        string[] installs = [.. calls.Where(call => call.Contains(" install ", StringComparison.Ordinal))];
        string expected = $" install -y --no-install-recommends ca-certificates {packages}";
        Assert.EndsWith(expected, Assert.Single(installs), StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_machine_that_has_everything_gets_no_apt_get_call()
    {
        ProgramRun run = Install();

        Assert.True(run.ExitCode == 0, run.Errors);
        Assert.Empty(ReadCalls(AptCalls));
    }

    [Fact]
    public void Assert_a_missing_uv_alone_is_installed_without_apt_get()
    {
        AddUsersOwnPipx();

        ProgramRun run = Install(Uv);

        Assert.True(run.ExitCode == 0, run.Errors);
        Assert.StartsWith("install uv==", Assert.Single(ReadCalls(PipxCalls)), StringComparison.Ordinal);
        Assert.Empty(ReadCalls(AptCalls));
    }

    [Fact]
    public void Assert_a_missing_pipx_is_installed_and_then_installs_uv()
    {
        AddUsersOwnPipx();

        ProgramRun run = Install(Uv, PipxProgram);

        Assert.True(run.ExitCode == 0, run.Errors);
        Assert.EndsWith(" ca-certificates pipx", ReadCalls(AptCalls)[^1], StringComparison.Ordinal);
        Assert.StartsWith("install uv==", Assert.Single(ReadCalls(PipxCalls)), StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_pipx_still_missing_after_its_install_is_reported()
    {
        string folderInItsPlace = Path.Combine(_programs, PipxProgram);
        Directory.CreateDirectory(folderInItsPlace);

        ProgramRun run = Install(Uv, PipxProgram);

        Assert.NotEqual(0, run.ExitCode);
        Assert.Contains("install.sh: no pipx in ", run.Errors, StringComparison.Ordinal);
    }

    private ProgramRun Install(params string[] missing)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The programs this test runs are shell scripts.");
        foreach (string name in RealPrograms)
        {
            LinkRealProgram(name);
        }

        foreach (string name in CommandsOnAFullMachine.Except(missing))
        {
            AddProgram(name, FailingTool);
        }

        AddProgram("dotnet", Dotnet);
        AddProgram("apt-get", AptGet);
        AddProgram("sudo", Sudo);
        AddProgram(missing.Contains(PipxProgram) ? "pipx.installed" : PipxProgram, Pipx);
        AddProgram("uv.installed", FailingTool);
        File.WriteAllText(Path.Combine(_programs, SdkList), missing.Contains(Sdk) ? "" : SdkLine + "\n");
        ProcessStartInfo start = new ProcessStartInfo("bash", [CopyScriptWithMockPrograms()]);
        start.Environment["PATH"] = $"{_userPrograms}:{_programs}";
        return ProgramRun.Start(start);
    }

    private string CopyScriptWithMockPrograms()
    {
        string script = File.ReadAllText(Path.Combine(Repository.FindRoot(), "install.sh"));
        Assert.Contains(SystemPrograms, script, StringComparison.Ordinal);
        string copy = Path.Combine(_checkout, "install.sh");
        string mockPrograms = $"system_programs='{_programs}'";
        File.WriteAllText(copy, script.Replace(SystemPrograms, mockPrograms, StringComparison.Ordinal));
        return copy;
    }

    private void AddUsersOwnPipx() =>
        ExecutableScript.Create(Path.Combine(_userPrograms, PipxProgram), FailingTool);

    private void LinkRealProgram(string name)
    {
        string real = Environment.GetEnvironmentVariable("PATH")!
            .Split(Path.PathSeparator)
            .Select(folder => Path.Combine(folder, name))
            .First(File.Exists);
        File.CreateSymbolicLink(Path.Combine(_programs, name), real);
    }

    private void AddProgram(string name, string script) =>
        ExecutableScript.Create(Path.Combine(_programs, name), script);

    private string[] ReadCalls(string file)
    {
        string path = Path.Combine(_programs, file);
        return File.Exists(path) ? File.ReadAllLines(path) : [];
    }
}
