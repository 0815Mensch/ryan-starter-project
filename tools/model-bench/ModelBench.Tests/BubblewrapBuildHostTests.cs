using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class BubblewrapBuildHostTests : IAsyncLifetime
{
    private const string Token = "token-of-the-user";

    private const string ShowsEveryVariable = "env; cat /proc/[0-9]*/environ | tr '\\0' '\\n'";

    private readonly BubblewrapFixture _fixture = new BubblewrapFixture();

    public enum Place
    {
        Repository,
        Results,
        Home,
        HomeOfRoot,
        PasswordHashes,
        HostName,
        TemporaryFolderOfTheSession,
        KernelObjects,
    }

    public enum Address
    {
        ProgramOnTheComputer,
        Internet,
        ProxyOfTheUser,
    }

    public async ValueTask InitializeAsync() => await BubblewrapOrSkip.StartAsync();

    public ValueTask DisposeAsync()
    {
        _fixture.Dispose();
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData(Place.Repository)]
    [InlineData(Place.Results)]
    [InlineData(Place.Home)]
    [InlineData(Place.HomeOfRoot)]
    [InlineData(Place.PasswordHashes)]
    [InlineData(Place.HostName)]
    [InlineData(Place.TemporaryFolderOfTheSession)]
    [InlineData(Place.KernelObjects)]
    public async Task Assert_what_lies_outside_the_copy_cannot_be_seen(Place place)
    {
        string path = LocatePlace(place);
        Assert.True(Path.Exists(path), $"{path} is not on this computer, so nothing is shown by its absence.");

        Assert.Equal("closed\n", await _fixture.ReadAsync($"[ -e '{path}' ] && echo open || echo closed"));
    }

    [Fact]
    public async Task Assert_beside_the_copy_only_the_git_settings_can_be_seen()
    {
        string listed = await _fixture.ReadAsync("ls -A ..; ls -A /etc /home /tmp");

        Assert.Equal(
            "copy\ngit-empty\ngit-settings\n/etc:\npasswd\n\n/home:\nbench\n\n/tmp:\nmodelbench\n",
            listed);
    }

    [Fact]
    public async Task Assert_a_process_of_the_computer_cannot_be_seen()
    {
        string commands = await _fixture.ReadAsync("cat /proc/[0-9]*/comm | sort -u");

        Assert.Equal("bash\nbwrap\ncat\nsort\n", commands);
    }

    [Fact]
    public async Task Assert_only_the_copy_can_be_written()
    {
        string settings = string.Join(' ', Git.ListSettingsFiles(_fixture.Workspace.WorkFolder));

        string writable = await _fixture.ReadAsync(
            $"""
            shopt -s globstar
            for path in . /tmp "$HOME" .git .git/config / /usr /usr/bin /packages /etc/passwd /dev {settings} \
              /proc/sysrq-trigger /proc/sys/**; do
              if [ -w "$path" ]; then echo "$path"; fi
            done
            echo built > output.txt
            """);

        Assert.Equal(".\n/tmp\n/home/bench\n", writable);
        Assert.Equal("built\n", await ReadCopyAsync("output.txt"));
    }

    [Theory]
    [InlineData(Address.ProgramOnTheComputer)]
    [InlineData(Address.Internet)]
    [InlineData(Address.ProxyOfTheUser)]
    public async Task Assert_no_address_can_be_reached(Address address)
    {
        using TcpListener listener = new TcpListener(IPAddress.Loopback, port: 0);
        listener.Start();
        string target = address switch
        {
            Address.Internet => "1.1.1.1/443",
            Address.ProxyOfTheUser => ReadProxyOrSkip(),
            _ => $"127.0.0.1/{((IPEndPoint)listener.LocalEndpoint).Port}",
        };

        string answer = await _fixture.ReadAsync(
            $"(exec 3<>/dev/tcp/{target}) 2>/dev/null && echo open || echo closed");

        Assert.Equal("closed\n", answer);
    }

    [Theory]
    [InlineData("localhost.localdomain")]
    [InlineData("example.com")]
    public async Task Assert_no_name_is_resolved(string name) =>
        Assert.Equal("closed\n", await _fixture.ReadAsync($"getent hosts {name} && echo open || echo closed"));

    [Fact]
    public async Task Assert_no_variable_of_the_user_is_handed_to_a_build()
    {
        SetVariablesOfTheUser();

        AssertNoVariableOfTheUser(await _fixture.ReadAsync(ShowsEveryVariable));
    }

    [Fact]
    public async Task Assert_no_variable_of_the_user_is_handed_to_a_shell_command()
    {
        SetVariablesOfTheUser();

        ProcessOutcome outcome = await _fixture.RunInShellOfTheUserAsync(_fixture.Wrap(ShowsEveryVariable));

        AssertNoVariableOfTheUser(outcome.Output);
    }

    [Fact]
    public async Task Assert_a_command_has_no_root_rights_and_makes_no_namespace()
    {
        string rights = await _fixture.ReadAsync(
            """
            id -u
            hostname 2>/dev/null || cat /proc/sys/kernel/hostname
            grep -E '^Cap(Prm|Eff|Bnd|Amb)|^NoNewPrivs' /proc/self/status | tr -d '\t'
            unshare --user true 2>/dev/null && echo open || echo closed
            """);

        string none = new string('0', 16);
        Assert.Equal(
            $"1000\nbench\nCapPrm:{none}\nCapEff:{none}\nCapBnd:{none}\nCapAmb:{none}\nNoNewPrivs:1\nclosed\n",
            rights);
    }

    [Fact]
    public async Task Assert_an_exit_code_and_output_come_back() =>
        Assert.Equal(
            new Finished(ExitCode: 7, Output: "late fee\n", Errors: "red\n"),
            await _fixture.RunAsync("echo 'late fee'; echo red >&2; exit 7"));

    private static string ReadProxyOrSkip()
    {
        string proxy = Environment.GetEnvironmentVariable("HTTPS_PROXY") ?? "";
        bool isAddress = Uri.TryCreate(proxy, UriKind.Absolute, out Uri? address);
        Assert.SkipUnless(isAddress && address is not null, "This computer has no proxy.");
        return $"{address.Host}/{address.Port}";
    }

    private static void AssertNoVariableOfTheUser(string variables)
    {
        Assert.Contains("HOME=/home/bench", variables, StringComparison.Ordinal);
        Assert.DoesNotContain(Token, variables, StringComparison.Ordinal);
        Assert.DoesNotContain("PROXY", variables, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("LC_ALL", variables, StringComparison.Ordinal);
    }

    private void SetVariablesOfTheUser()
    {
        _fixture.UserVariables["GH_TOKEN"] = Token;
        _fixture.UserVariables["HTTPS_PROXY"] = $"http://{Token}@proxy.invalid:3128";
        _fixture.UserVariables["LC_ALL"] = "C";
    }

    private string LocatePlace(Place place) => place switch
    {
        Place.Repository => _fixture.RepositoryFolder,
        Place.Results => _fixture.ResultsFolder,
        Place.Home => _fixture.HomeFolder,
        Place.HomeOfRoot => "/root",
        Place.PasswordHashes => "/etc/shadow",
        Place.HostName => "/etc/hostname",
        Place.TemporaryFolderOfTheSession => _fixture.Workspace.TempFolder,
        Place.KernelObjects => "/sys/kernel",
        _ => throw new UnreachableException(),
    };

    private Task<string> ReadCopyAsync(string file) =>
        File.ReadAllTextAsync(Path.Combine(_fixture.Copy, file), TestContext.Current.CancellationToken);
}
