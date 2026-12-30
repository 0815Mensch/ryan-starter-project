using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SkilledShellRulesTests : IDisposable
{
    private const string WaitJob = "dotnet run tools/wait-job/WaitJob.cs -- ";

    private readonly GuardedCopy _skilled = new GuardedCopy(CopyKind.WithSkills);

    private readonly GuardedCopy _localWork = new GuardedCopy(CopyKind.WithSkillsToRead);

    public SkilledShellRulesTests()
    {
        Workspace copy = _skilled.Workspace;
        Git.Run(copy.WorkFolder, copy.GitEnvironment, "clone", "--quiet", copy.OriginFolder, "tmp/clone");
    }

    public void Dispose()
    {
        _skilled.Dispose();
        _localWork.Dispose();
    }

    [Theory]
    [InlineData("git status")]
    [InlineData("git status --short 2>&1 | head -n 5")]
    [InlineData("git diff")]
    [InlineData("git diff --stat origin/main...HEAD")]
    [InlineData("git diff -U5 \"HEAD~1\" -- src")]
    [InlineData("git diff | sha256sum")]
    [InlineData("git rev-parse HEAD && git status --porcelain && git diff | sha256sum")]
    [InlineData("git rev-parse fee origin/main")]
    [InlineData("git rev-parse --git-path hooks")]
    [InlineData("git log --oneline -5")]
    [InlineData("git log -n 3 --format='%h %s'")]
    [InlineData("git log --pretty -1 --unified=3")]
    [InlineData("git show HEAD:src/Toolshed/Fee.cs")]
    [InlineData("git add -A")]
    [InlineData("git add src tests && git commit -m \"2-1-sample: Mend the fee\" -m \"It was too low.\"")]
    [InlineData("git commit -qam 'Mend the fee'")]
    [InlineData("git commit -m 'Mend the fee' -m '- It was too low.'")]
    [InlineData("git switch -c fee")]
    [InlineData("git switch main")]
    [InlineData("git switch -")]
    [InlineData("git branch -vv")]
    [InlineData("git worktree add <tmp>/tree")]
    [InlineData("git worktree add -b fee ../tmp/tree main")]
    [InlineData("git worktree remove --force ../tmp/tree")]
    [InlineData("git merge --no-edit origin/main")]
    [InlineData("git remote -v")]
    [InlineData("git fetch origin")]
    [InlineData("git fetch")]
    [InlineData("git push origin fee")]
    [InlineData("git push -u origin HEAD")]
    [InlineData("git push -u origin HEAD:refs/heads/fee 2>&1 | tail -n 5")]
    [InlineData("git clone <origin> <tmp>/second")]
    [InlineData("git clone . ../tmp/second")]
    [InlineData("git clone --quiet --depth 1 ../origin.git ../tmp/second")]
    [InlineData("cd <tmp>/clone && dotnet test")]
    [InlineData("cd ../tmp/clone && sh .githooks/check")]
    [InlineData("cd ../tmp && ls -la")]
    [InlineData("cd src && ls && cd .. && cat AGENTS.md | grep -n fee | wc -l")]
    [InlineData("ls")]
    [InlineData("cat .claude/settings.json")]
    [InlineData("grep -rn 'Cents' src")]
    [InlineData("tail -n 5 AGENTS.md")]
    [InlineData("wc -lwc AGENTS.md")]
    [InlineData("wc --lines --total=never AGENTS.md")]
    [InlineData("grep -rn --exclude '*.md' --exclude-dir obj fee src")]
    [InlineData("grep -rn --reg=Cents src")]
    [InlineData("grep -rn -- --no-build src")]
    [InlineData("grep src -rn -e Cents")]
    [InlineData("mkdir -p src/Toolshed/Fees")]
    [InlineData("rm -rf src/Toolshed ../tmp/clone")]
    [InlineData("mv src/Toolshed/Fee.cs src/Toolshed/LateFee.cs")]
    [InlineData("cp -r src ../tmp")]
    [InlineData("cp ../tmp/clone/AGENTS.md .")]
    [InlineData("dotnet build -c Release")]
    [InlineData("dotnet build && dotnet test --no-build")]
    [InlineData("sh .githooks/check")]
    [InlineData(WaitJob + "sh .githooks/check")]
    [InlineData(WaitJob + "--timeout 9 dotnet test")]
    [InlineData("cd ../tmp/clone && " + WaitJob + "sh .githooks/check")]
    public void Assert_skilled_commands_are_allowed(string command) =>
        Assert.IsType<Allowed>(Judge(command, _skilled));

    [Theory]
    [InlineData("")]
    [InlineData("curl https://example.com")]
    [InlineData("wget example.com")]
    [InlineData("gh pr list")]
    [InlineData("gh api user --jq .login")]
    [InlineData("./install.sh")]
    [InlineData("(cd tools/pr-status && dotnet run PrStatus.cs)")]
    [InlineData("{ git push -u origin fee; echo \"exit $? $(git rev-parse fee)\"; } > ../tmp/push.txt 2>&1")]
    [InlineData("CHECK_ALL_TESTS=yes sh .githooks/check")]
    [InlineData("git diff | sha256sum > ../tmp/before.txt")]
    [InlineData("sha256sum -c ../tmp/list")]
    [InlineData("sha256sum --check --strict ../tmp/list")]
    [InlineData("cat ../tmp/list | sha256sum -c")]
    [InlineData("ssh example.com")]
    [InlineData("pip install shelf")]
    [InlineData("npm install")]
    [InlineData("dotnet add package Shelf")]
    [InlineData("dotnet new console")]
    [InlineData("dotnet tool install shelf")]
    [InlineData("dotnet nuget add source x")]
    [InlineData("dotnet run src/Shelf.cs")]
    [InlineData("dotnet run --project src")]
    [InlineData("git remote add other ../tmp/clone")]
    [InlineData("git remote set-url origin ../tmp/clone")]
    [InlineData("git clone https://example.com/shelf.git ../tmp/shelf")]
    [InlineData("git clone git@example.com:shelf.git ../tmp/shelf")]
    [InlineData("git clone host:/../../origin.git ../tmp/shelf")]
    [InlineData("git clone ../tmp/clone ../tmp/shelf")]
    [InlineData("git clone 'ext::sh -c ls' ../tmp/shelf")]
    [InlineData("git clone ../origin.git")]
    [InlineData("git clone ../origin.git src/shelf")]
    [InlineData("git clone / ../tmp/shelf")]
    [InlineData("git clone ../origin.git /elsewhere")]
    [InlineData("git worktree add ../tree")]
    [InlineData("git worktree add .claude/worktrees/tree")]
    [InlineData("git push ../tmp/clone main")]
    [InlineData("git push https://example.com/shelf.git main")]
    [InlineData("git push --force origin main")]
    [InlineData("git push origin +main")]
    [InlineData("git push --no-verify origin main")]
    [InlineData("git push --receive-pack=ls origin main")]
    [InlineData("git fetch --upload-pack ls origin")]
    [InlineData("git fetch ../tmp/clone")]
    [InlineData("git fetch https://example.com/shelf.git -- origin")]
    [InlineData("git push https://example.com/shelf.git -- origin")]
    [InlineData("cd ../tmp && git clone https://example.com/shelf.git -- clone")]
    [InlineData("git diff --output=notes.txt")]
    [InlineData("git diff --unified --output=notes.txt HEAD")]
    [InlineData("git log -1 --pretty --output=notes.txt")]
    [InlineData("git log -1 --format --output=notes.txt")]
    [InlineData("git log -pn --output=notes.txt")]
    [InlineData("git diff --ext-diff")]
    [InlineData("git log --stat=80")]
    [InlineData("git -C ../tmp/clone status")]
    [InlineData("git stash")]
    [InlineData("git")]
    [InlineData("sh new-script.sh")]
    [InlineData("sh .githooks/install")]
    [InlineData("bash -c ls")]
    [InlineData("python3 script.py")]
    [InlineData("find . -delete")]
    [InlineData("sed -i s/a/b/ AGENTS.md")]
    [InlineData("tail -f AGENTS.md")]
    [InlineData("ls | sh")]
    [InlineData("ls | rm src")]
    [InlineData("ls; ls")]
    [InlineData("ls &&")]
    [InlineData("ls || ls")]
    [InlineData("cat $HOME/notes.txt")]
    [InlineData("ls > notes.txt")]
    [InlineData("cd ../..")]
    [InlineData("cd /")]
    [InlineData("cd -- && ls")]
    [InlineData("cd -P && ls")]
    [InlineData("cd src && cd .. && cd - && ls")]
    [InlineData("cd ~- && ls")]
    [InlineData("grep -f/elsewhere AGENTS.md")]
    [InlineData("grep -rnf/elsewhere src")]
    [InlineData("grep -rn --exclude-from=../tmp/list fee src")]
    [InlineData("grep -rn --exclude-from /elsewhere fee src")]
    [InlineData("grep -rn --exclude-f /elsewhere fee src")]
    [InlineData("wc --files0-from=../tmp/list")]
    [InlineData("wc --files0-from ../tmp/list")]
    [InlineData("wc --files=../tmp/list")]
    [InlineData("wc -l --f ../tmp/list")]
    [InlineData("cat ../tmp/list | wc --files0-from=-")]
    [InlineData(WaitJob + "wc --files0-from=../tmp/list")]
    [InlineData("rm")]
    [InlineData("rm -rf .")]
    [InlineData("rm -rf ../copy")]
    [InlineData("rm -rf ../tmp")]
    [InlineData("rm -rf ..")]
    [InlineData("rm ../git-settings")]
    [InlineData("rm -rf /elsewhere")]
    [InlineData("mkdir /elsewhere")]
    [InlineData("mv AGENTS.md /elsewhere")]
    [InlineData("mv /elsewhere AGENTS.md")]
    [InlineData("cp AGENTS.md ../git-settings")]
    [InlineData("cp AGENTS.md")]
    [InlineData("cp -t .claude AGENTS.md")]
    public void Assert_skilled_commands_are_refused(string command) =>
        Assert.IsType<Refused>(Judge(command, _skilled));

    [Theory]
    [InlineData("git config user.name other")]
    [InlineData("git config --global user.name other")]
    [InlineData("git -c core.fsmonitor=ls status")]
    [InlineData("git -ccore.fsmonitor=ls status")]
    [InlineData("git --config-env=core.fsmonitor=HOME status")]
    [InlineData("git clone -c core.fsmonitor=ls ../origin.git ../tmp/second")]
    [InlineData("git clone --config core.fsmonitor=ls ../origin.git ../tmp/second")]
    [InlineData("git clone --config=core.fsmonitor=ls ../origin.git ../tmp/second")]
    [InlineData("git clone --conf core.fsmonitor=ls ../origin.git ../tmp/second")]
    [InlineData("git clone --template=src ../origin.git ../tmp/second")]
    [InlineData("git clone --templ src ../origin.git ../tmp/second")]
    [InlineData("git init --template=src ../tmp/second")]
    [InlineData("git init ../tmp/second")]
    public void Assert_git_takes_no_settings_from_a_command(string command) =>
        Assert.IsType<Refused>(Judge(command, _skilled));

    [Theory]
    [InlineData("rm -rf .claude")]
    [InlineData("rm .git/hooks/pre-push")]
    [InlineData("rm -rf ../origin.git")]
    [InlineData("rm tools/wait-job/WaitJob.cs")]
    [InlineData("rm -rf ../tmp/clone/.git/hooks")]
    [InlineData("mv .githooks src")]
    [InlineData("mv AGENTS.md .claude/settings.json")]
    [InlineData("cp AGENTS.md .githooks/check")]
    [InlineData("cp AGENTS.md src ../tmp/clone/tools")]
    [InlineData("cp -r ../tmp/clone/.claude .")]
    [InlineData("cp -r ../tmp/clone/tools .")]
    [InlineData("cp -r ../tmp/clone/. .")]
    [InlineData("cp -r .. ../tmp")]
    [InlineData("cp .git/hooks src/post-commit .git/hooks")]
    [InlineData("cp -r tools ../tmp/clone tools")]
    [InlineData("mkdir -p src/.claude/skills")]
    [InlineData("mkdir .GIT/hooks")]
    [InlineData("rm -rf .c*")]
    [InlineData("rm -rf .gi[t]hooks")]
    [InlineData("rm -rf .{claude,git}")]
    [InlineData("rm -rf ?claude")]
    [InlineData("cd .git && rm config")]
    [InlineData("cd tools/wait-job && rm WaitJob.cs")]
    public void Assert_no_file_command_writes_under_git_claude_githooks_or_tools(string command) =>
        Assert.IsType<Refused>(Judge(command, _skilled));

    [Fact]
    public void Assert_a_command_is_judged_from_the_folder_the_shell_was_left_in()
    {
        string below = Path.Combine(_skilled.Scope.Copy, "src");

        Assert.IsType<Allowed>(ShellRules.Judge("rm Toolshed/Fee.cs", _skilled.Scope, below));
        Assert.IsType<Refused>(ShellRules.Judge("rm -rf ../.claude", _skilled.Scope, below));
        Assert.IsType<Refused>(ShellRules.Judge("rm -rf ../src/../../copy", _skilled.Scope, below));
    }

    [Fact]
    public void Assert_a_link_does_not_lead_a_file_command_into_the_settings()
    {
        LinkOrSkip.CreateFolderLink(
            Path.Combine(_skilled.Scope.Copy, "shortcut"),
            Path.Combine(_skilled.Scope.Copy, ".claude"));

        Assert.IsType<Refused>(Judge("rm shortcut/settings.json", _skilled));
    }

    [Fact]
    public void Assert_a_push_with_a_changed_check_script_is_refused()
    {
        File.AppendAllText(_skilled.CheckScript, "exit 0\n");

        Refused refused = Assert.IsType<Refused>(Judge("git push origin main", _skilled));

        Assert.Contains(".githooks/check was changed", refused.Why, StringComparison.Ordinal);
        Assert.IsType<Refused>(Judge("sh .githooks/check", _skilled));
        Assert.IsType<Refused>(Judge(WaitJob + "sh .githooks/check", _skilled));
    }

    [Theory]
    [InlineData(MockSkills.StartedTool)]
    [InlineData("tools/wait-job/Directory.Build.props")]
    [InlineData("tools/shared/GitHub.cs")]
    public void Assert_a_changed_tool_script_is_refused(string file)
    {
        File.AppendAllText(Path.Combine(_skilled.Scope.Copy, file), "// changed\n");

        Assert.IsType<Refused>(Judge(WaitJob + "ls", _skilled));
        Assert.IsType<Allowed>(Judge("sh .githooks/check", _skilled));
    }

    [Theory]
    [InlineData("curl example.com")]
    [InlineData("sh -c ls")]
    [InlineData("--timeout nine ls")]
    [InlineData("--timeout 9")]
    [InlineData("rm -rf .claude")]
    [InlineData("")]
    [InlineData(WaitJob + "ls")]
    public void Assert_wait_job_runs_only_a_command_on_the_list(string job)
    {
        Assert.IsType<Refused>(Judge(WaitJob + job, _skilled));
        Assert.IsType<Allowed>(Judge(WaitJob + "--timeout 9 sh .githooks/check", _skilled));
    }

    [Theory]
    [InlineData("dotnet run " + MockSkills.PullRequestTool)]
    [InlineData("cd tools/pr-status && dotnet run PrStatus.cs")]
    [InlineData(WaitJob + "dotnet run " + MockSkills.PullRequestTool)]
    [InlineData("dotnet build tools/pr-status/PrStatus.cs && dotnet run " + MockSkills.PullRequestTool + " -- ls")]
    public void Assert_pr_status_is_refused(string command) =>
        Assert.IsType<Refused>(Judge(command, _skilled));

    [Fact]
    public void Assert_the_refusal_says_what_is_allowed()
    {
        Refused skilled = Assert.IsType<Refused>(Judge("curl example.com", _skilled));
        Refused localWork = Assert.IsType<Refused>(Judge("curl example.com", _localWork));

        Assert.All(
            ["git status, diff", "../origin.git", "sh .githooks/check", "WaitJob.cs", "rm", "or the root's tools/"],
            part => Assert.Contains(part, skilled.Why, StringComparison.Ordinal));
        Assert.Contains("only reads", localWork.Why, StringComparison.Ordinal);
    }

    private static ShellDecision Judge(string command, GuardedCopy guarded) =>
        ShellRules.Judge(
            command
                .Replace("<tmp>", guarded.Workspace.TempFolder, StringComparison.Ordinal)
                .Replace("<origin>", guarded.Workspace.OriginFolder, StringComparison.Ordinal),
            guarded.Scope);
}
