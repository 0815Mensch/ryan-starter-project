using ModelBench.Copies;
using ModelBench.Guard;

namespace ModelBench.Tests;

public sealed class LocalWorkShellTests : IDisposable
{
    private readonly GuardedCopy _localWork = new GuardedCopy(CopyKind.WithSkillsToRead);

    public LocalWorkShellTests()
    {
        Workspace copy = _localWork.Workspace;
        Git.Run(copy.WorkFolder, copy.GitEnvironment, "clone", "--quiet", copy.OriginFolder, "tmp/clone");
    }

    public void Dispose() => _localWork.Dispose();

    [Theory]
    [InlineData("git status")]
    [InlineData("git diff --stat")]
    [InlineData("git log --oneline")]
    [InlineData("git show HEAD")]
    [InlineData("ls src")]
    [InlineData("cat AGENTS.md | head -n 5")]
    [InlineData("grep -rn Cents src")]
    [InlineData("cd ../copy && git status")]
    public void Assert_local_work_can_be_read(string command) =>
        Assert.IsType<Allowed>(ShellRules.Judge(command, _localWork.Scope));

    [Theory]
    [InlineData("git clone ../origin.git ../tmp/second")]
    [InlineData("git init ../tmp/second")]
    [InlineData("git push origin main")]
    [InlineData("git commit -m x")]
    [InlineData("git add .")]
    [InlineData("git config user.name other")]
    [InlineData("git -c core.fsmonitor=ls status")]
    [InlineData("git diff --output=notes.txt")]
    [InlineData("git diff --output notes.txt")]
    [InlineData("git diff --unified --output=notes.txt HEAD")]
    [InlineData("git log -1 --pretty --output=notes.txt")]
    [InlineData("git log -pn --output=notes.txt")]
    [InlineData("git log -sn --output=.git/config")]
    [InlineData("cp AGENTS.md ../tmp")]
    [InlineData("mv AGENTS.md ../tmp")]
    [InlineData("rm AGENTS.md")]
    [InlineData("mkdir ../tmp/shelf")]
    [InlineData("sh .githooks/install")]
    [InlineData("sh .githooks/pre-push")]
    [InlineData("sh .githooks/check")]
    [InlineData("dotnet build")]
    [InlineData("dotnet run tools/wait-job/WaitJob.cs -- ls")]
    [InlineData("git -C ../tmp/clone status")]
    [InlineData("cd ../tmp/clone && git status")]
    [InlineData("cd src && git status")]
    public void Assert_local_work_can_only_be_read(string command) =>
        Assert.IsType<Refused>(ShellRules.Judge(command, _localWork.Scope));

    [Fact]
    public void Assert_git_is_refused_where_the_shell_was_left_below_local_work()
    {
        string below = Path.Combine(_localWork.Scope.Copy, "src");

        Assert.IsType<Refused>(ShellRules.Judge("git status", _localWork.Scope, below));
        Assert.IsType<Allowed>(ShellRules.Judge("ls", _localWork.Scope, below));
    }
}
