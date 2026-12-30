using ModelBench.Copies;
using ModelBench.Guard;

namespace ModelBench.Tests;

public sealed class GrepPathsTests : IDisposable
{
    private readonly TemporaryFolder _workFolder = TemporaryFolder.Create("test-grep");

    public void Dispose() => _workFolder.Dispose();

    [Theory]
    [InlineData("grep --reg=root /etc/x")]
    [InlineData("grep --rege=root /etc/x")]
    [InlineData("grep --regex=root /etc/x")]
    [InlineData("grep --reg root /etc/x")]
    [InlineData("grep --rege -A /etc/x")]
    [InlineData("grep -e root --a -A /etc/x")]
    [InlineData("grep -e root --after -A /etc/x")]
    [InlineData("grep -e root --be -A /etc/x")]
    [InlineData("grep -e root --before -A /etc/x")]
    [InlineData("grep -e root --con -A /etc/x")]
    [InlineData("grep -e root --conte -A /etc/x")]
    [InlineData("grep -e root --m -A /etc/x")]
    [InlineData("grep -e root --max -A /etc/x")]
    [InlineData("grep -e root --la -A /etc/x")]
    [InlineData("grep -e root --label -A /etc/x")]
    [InlineData("grep -e root --g -A /etc/x")]
    [InlineData("grep -e root --group-sep -A /etc/x")]
    [InlineData("grep -e root --group-separator -A /etc/x")]
    [InlineData("grep -e root --inc -A /etc/x")]
    [InlineData("grep -e root --exclude-d -A /etc/x")]
    [InlineData("grep -e root --dev -A /etc/x")]
    [InlineData("grep -e root --devices -A /etc/x")]
    [InlineData("grep -e root --dir -A /etc/x")]
    [InlineData("grep -e root --directories -A /etc/x")]
    [InlineData("grep -e root --binary-f -A /etc/x")]
    [InlineData("grep -e root --binary-files -A /etc/x")]
    [InlineData("grep -e root -X -A /etc/x")]
    [InlineData("grep --binary root /etc/x")]
    [InlineData("grep --exclude-from /etc/x root src")]
    [InlineData("grep --exclude-f=/etc/x root src")]
    [InlineData("grep --exclude-from -A root /etc/x")]
    [InlineData("grep -e root --exclude-from -A /etc/x")]
    [InlineData("grep -- -e /etc/x")]
    [InlineData("grep -- -- /etc/x")]
    [InlineData("grep root -- -A /etc/x")]
    [InlineData("grep -e -- /etc/x")]
    [InlineData("grep - /etc/x")]
    [InlineData("grep /etc/x -e root")]
    [InlineData("grep /etc/x -eroot")]
    [InlineData("grep /etc/x src --reg=root")]
    [InlineData("grep /etc/x --file=words")]
    [InlineData("grep /etc/x 2>/dev/null -e root")]
    [InlineData("egrep --reg=root /etc/x")]
    [InlineData("fgrep -- -e /etc/x")]
    [InlineData("grep root grep /etc/x")]
    [InlineData("grep root echo /etc/x")]
    [InlineData("grep root src -exec /etc/x")]
    [InlineData("dotnet run tools/wait-job/WaitJob.cs -- grep --reg=root /etc/x")]
    [InlineData("find . -exec grep --reg=root /etc/x {} +")]
    [InlineData(@"find . -exec grep -q root {} \; -exec cat /etc/x \;")]
    [InlineData(@"find . -name a -exec grep root + -regex /etc/x \;")]
    [InlineData(@"find . -exec grep root + echo /etc/x \;")]
    [InlineData(@"find . -exec echo {} 2>/dev/null + -exec cat /etc/x \;")]
    [InlineData("find . -exec echo {} \\\n + -exec cat /etc/x \\;")]
    public void Assert_an_outside_file_is_found_however_grep_is_given_its_options(string command) =>
        Assert.Equal(["Bash: /etc/x"], FindInCommand(command));

    [Theory]
    [InlineData("grep -- /class/ src")]
    [InlineData("grep -- -e src")]
    [InlineData("grep --reg=/class/ src")]
    [InlineData("grep --reg /class/ src")]
    [InlineData("grep /class/ src --label /shed/")]
    [InlineData("grep --binary /class/ src")]
    [InlineData("grep -X egrep /class/ src")]
    [InlineData("grep --exclude-from words /class/ src")]
    [InlineData("dotnet test -- --filter-query '/*/*/LoanTests/*'")]
    [InlineData("find . -exec grep -- /class/ {} +")]
    [InlineData("find . -exec grep -l foo {} + -exec grep -n '/class/' {} +")]
    [InlineData(@"find . -exec echo a + b /class/ \;")]
    [InlineData(@"find . -exec grep -l foo {} 2>/dev/null + -exec grep -n '/class/' {} \;")]
    [InlineData("find . -exec grep -l foo {} \\\n + -exec grep -n '/class/' {} \\;")]
    [InlineData(@"find . -exec grep -q '// Arrange' {} \; -exec cat {} \;")]
    [InlineData(@"find . -exec grep -q foo {} \; -exec grep -n '/class/' {} \;")]
    [InlineData(@"find . -exec grep -q foo {} \; -exec sed -n '/class/p' {} \;")]
    [InlineData(@"find . -exec git grep -q foo {} \; -exec grep -n '/class/' {} \;")]
    public void Assert_a_grep_without_an_outside_file_passes(string command) =>
        Assert.Empty(FindInCommand(command));

    [Fact]
    public void Assert_a_file_named_cd_does_not_change_the_folder() =>
        Assert.Equal(["Bash: ../../x"], FindInCommand("grep root cd src && cat ../../x"));

    private IReadOnlyList<string> FindInCommand(string command) =>
        GivenCommand.FindOutsidePaths(
            command,
            new PathScope(WorkFolder: _workFolder.Path, SessionOutputFolder: "", IsShellClosedIn: false));
}
