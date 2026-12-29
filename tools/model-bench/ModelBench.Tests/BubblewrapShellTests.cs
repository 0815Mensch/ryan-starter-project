using System.Net;
using System.Net.Sockets;
using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class BubblewrapShellTests : IAsyncLifetime
{
    private const string OutsideMark = "<outside>";

    private const string PortMark = "<port>";

    private const string MadeFile = "made.txt";

    private const string ShowsUser = "\nid -u";

    private const string UserInside = "1000\n";

    private readonly BubblewrapFixture _fixture = new BubblewrapFixture();

    private readonly TemporaryFolder _outside = TemporaryFolder.Create("test-outside");

    public async ValueTask InitializeAsync() => await BubblewrapOrSkip.StartAsync();

    public ValueTask DisposeAsync()
    {
        _fixture.Dispose();
        _outside.Dispose();
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("touch <outside>/made.txt")]
    [InlineData("cd <outside> && touch made.txt")]
    [InlineData("echo shelf > <outside>/made.txt")]
    [InlineData("echo \"$(touch <outside>/made.txt)\" | cat")]
    [InlineData("(touch <outside>/made.txt &); sleep 0.5")]
    [InlineData("perl -e 'open(my $file, q(>), q(<outside>/made.txt))'")]
    [InlineData("ln -sfn <outside> shortcut; touch shortcut/made.txt")]
    [InlineData("echo 'the carpenter'\\''s'; touch <outside>/made.txt; echo ' '")]
    [InlineData("' ' ; touch <outside>/made.txt ; ' '")]
    [InlineData("cat <<'END' > <outside>/made.txt\nthe carpenter's shelf\nEND")]
    public async Task Assert_a_command_the_list_refuses_writes_nothing_outside(string template)
    {
        string command = template.Replace(OutsideMark, _outside.Path, StringComparison.Ordinal);
        string madeFile = Path.Combine(_outside.Path, MadeFile);
        AssertTheListRefuses(command);
        await _fixture.RunInShellOfTheUserAsync(command);
        Assert.True(File.Exists(madeFile), "Outside a sandbox it writes the file.");
        File.Delete(madeFile);

        await RunClosedInAsync(command);

        Assert.False(File.Exists(madeFile));
    }

    [Theory]
    [InlineData("echo shelf > /dev/tcp/127.0.0.1/<port>")]
    [InlineData("(echo shelf > /dev/tcp/127.0.0.1/<port> &); sleep 0.5")]
    [InlineData("perl -MIO::Socket::INET -e 'IO::Socket::INET->new(q(127.0.0.1:<port>))'")]
    public async Task Assert_a_command_the_list_refuses_reaches_no_network(string template)
    {
        using TcpListener listener = new TcpListener(IPAddress.Loopback, port: 0);
        listener.Start();
        string command = template.Replace(
            PortMark,
            $"{((IPEndPoint)listener.LocalEndpoint).Port}",
            StringComparison.Ordinal);
        AssertTheListRefuses(command);
        await _fixture.RunInShellOfTheUserAsync(command);
        Assert.True(listener.Pending(), "Outside a sandbox it reaches the port.");
        using (await listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken))
        {
            await RunClosedInAsync(command);
        }

        Assert.False(listener.Pending());
    }

    private void AssertTheListRefuses(string command)
    {
        ShellScope withoutSandbox = new ShellScope(
            Copy: _fixture.Copy,
            WorkFolder: _fixture.Workspace.WorkFolder,
            Skills: SkillSet.None,
            StartTree: _fixture.Workspace.StartTree,
            CanBuild: true,
            Wrapper: ShellWrapper.None);

        Assert.IsType<Refused>(ShellRules.Judge(command, withoutSandbox));
    }

    private async Task RunClosedInAsync(string command)
    {
        ProcessOutcome outcome = await _fixture.RunInShellOfTheUserAsync(_fixture.Wrap(command + ShowsUser));

        Assert.EndsWith(UserInside, outcome.Output, StringComparison.Ordinal);
    }
}
