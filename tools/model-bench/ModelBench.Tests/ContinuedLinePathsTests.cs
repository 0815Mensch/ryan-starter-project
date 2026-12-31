using ModelBench.Copies;
using ModelBench.Guard;

namespace ModelBench.Tests;

public sealed class ContinuedLinePathsTests : IDisposable
{
    private readonly TemporaryFolder _workFolder = TemporaryFolder.Create("test-continued");

    public void Dispose() => _workFolder.Dispose();

    [Theory]
    [InlineData("grep root \\\n/etc/x")]
    [InlineData("grep root \\\n    /etc/x")]
    [InlineData("grep root \\\n\\\n/etc/x")]
    [InlineData("cat \\\n/etc/x")]
    [InlineData("cat /etc/\\\nx")]
    [InlineData("cat \"/etc/\\\nx\"")]
    [InlineData("cat \"\\\n/etc/\\\nx\"")]
    [InlineData("echo a\\\\\ncat /etc/x")]
    [InlineData("# note \\\ncat /etc/x")]
    [InlineData("cat <<END \\\n/etc/x\ntext\nEND\n")]
    [InlineData("cat <<END # \\\nEND\ncat /etc/x\n")]
    [InlineData("cat <<END 'a # b' \\\n/etc/x\ntext\nEND\n")]
    [InlineData("cat <<END \"a # b\" \\\n/etc/x\ntext\nEND\n")]
    [InlineData("cat <<END \"a \\\" # b\" \\\n/etc/x\ntext\nEND\n")]
    [InlineData("cat <<END \\ # \\\n/etc/x\ntext\nEND\n")]
    [InlineData("cat <<END a\\\\\ntext\nEND\ncat /etc/x")]
    public void Assert_an_outside_path_in_a_command_of_several_lines_is_found(string command) =>
        Assert.Equal(["Bash: /etc/x"], FindInCommand(command));

    [Theory]
    [InlineData("grep \\\n/class/ src")]
    [InlineData("grep \\\n    /class/ src")]
    [InlineData("gre\\\np /class/ src")]
    [InlineData("cat \\\n  src/Loan.cs")]
    [InlineData("cat '/etc/\\\nx'")]
    [InlineData("cat <<END \\\nsrc/Loan.cs\n/etc/x\nEND\n")]
    public void Assert_a_continued_command_without_an_outside_path_passes(string command) =>
        Assert.Empty(FindInCommand(command));

    [Theory]
    [InlineData("\"")]
    [InlineData("cat <<END ")]
    public void Assert_an_unclosed_text_with_many_continued_lines_is_read(string start)
    {
        string lines = string.Concat(Enumerable.Repeat("word \\\n", count: 2_000));

        Assert.Empty(FindInCommand(start + lines));
    }

    private IReadOnlyList<string> FindInCommand(string command) =>
        GivenCommand.FindOutsidePaths(
            command,
            new PathScope(WorkFolder: _workFolder.Path, SessionOutputFolder: "", IsShellClosedIn: false));
}
