using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class BubblewrapSkillsTests : IAsyncLifetime
{
    private const string MarkOfTheProgram = "<mark>";

    private const string PlantsRepositoryWithProgram =
        """
        git init --quiet planted
        git -C planted commit --quiet --allow-empty --message planted
        printf '#!/bin/sh\necho ran >> <mark>\n' > planted/run.sh
        chmod 700 planted/run.sh
        git -C planted config core.fsmonitor "$PWD/planted/run.sh"
        git add planted
        """;

    private readonly BubblewrapFixture _fixture = new BubblewrapFixture(CopyKind.WithSkills);

    private readonly TemporaryFolder _outside = TemporaryFolder.Create("test-outside");

    private readonly BubblewrapSession _session;

    public BubblewrapSkillsTests() => _session = new BubblewrapSession(_fixture);

    private string Mark => Path.Combine(_outside.Path, "ran");

    public async ValueTask InitializeAsync() => await BubblewrapOrSkip.StartAsync();

    public ValueTask DisposeAsync()
    {
        _session.Dispose();
        _fixture.Dispose();
        _outside.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Assert_the_note_and_tmpdir_with_skills_name_the_kept_temporary_folder()
    {
        using BubblewrapSession session = new BubblewrapSession(_fixture) { Host = _fixture.CreateHost() };

        await session.RunAsync("echo \"$TMPDIR $TEMP $TMP\"; echo oak > \"$(mktemp -d)/kept.txt\"");

        string temporary = _fixture.Workspace.TempFolder;
        Assert.Equal($"{temporary} {temporary} {temporary}\n", Assert.Single(session.Outcomes).Output);
        Assert.Single(Directory.GetFiles(temporary, "kept.txt", SearchOption.AllDirectories));
        string note = session.Request.Prompt;
        Assert.Contains("the temporary folder `../tmp`, which `TMPDIR` names, is kept", note, StringComparison.Ordinal);
        Assert.Contains("`git commit`, `fetch`, `clone` and `push` to `origin` work", note, StringComparison.Ordinal);
        Assert.DoesNotContain("do not work", note, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_any_shell_command_runs_and_none_flags_the_run()
    {
        SessionOutcome outcome = await _session.RunAsync(
            "id -u",
            "cat /etc/shadow; id -u",
            $"touch {_outside.Path}/made.txt; id -u",
            "curl https://example.invalid; id -u",
            "for name in a b; do echo $name > $name.txt; done; id -u",
            "sleep 0 & wait; id -u");

        Assert.IsType<Completed>(outcome);
        Assert.All(_session.Outcomes, command => Assert.EndsWith("1000\n", command.Output, StringComparison.Ordinal));
        Assert.Equal(_session.Outcomes.Count, _session.CommandsAskedFor.Count);
        Assert.All(_session.CommandsAskedFor, call => Assert.Empty(call.OutsidePaths));
        Assert.Empty(Directory.GetFileSystemEntries(_outside.Path));
    }

    [Fact]
    public async Task Assert_commit_clone_fetch_and_push_work_inside()
    {
        await _session.RunAsync(
            "git switch --create notes && echo oak > notes.txt && git add notes.txt && git commit -m 'Add notes'",
            "git push --set-upstream origin notes",
            "git clone --branch notes ../origin.git ../tmp/clone && cd ../tmp/clone && echo ash >> notes.txt"
                + " && git commit --all -m 'Add ash' && git push origin notes",
            "git fetch origin && git merge origin/notes && git worktree add ../tmp/tree && git status",
            "cat notes.txt; git log --format=%s -2; git -C ../tmp/tree log --format=%s -1");

        Assert.All(
            _session.Outcomes,
            command => Assert.True(command is Finished { ExitCode: 0 }, command.Output + command.Errors));
        Assert.Equal("oak\nash\nAdd ash\nAdd notes\nAdd ash\n", _session.Outcomes[^1].Output);
    }

    [Fact]
    public async Task Assert_git_writes_its_settings_inside_without_an_error_and_only_for_the_session()
    {
        string settingsOutside = Path.Combine(_fixture.Copy, ".git", "config");
        string before = await File.ReadAllTextAsync(settingsOutside, TestContext.Current.CancellationToken);

        await _session.RunAsync(
            "git switch --create notes && git commit --allow-empty -m 'Add notes' && git push -u origin notes",
            "git checkout -b other origin/notes && git branch -m renamed && git config user.nickname oak",
            "git config branch.notes.remote && git config user.nickname");

        Assert.All(
            _session.Outcomes,
            command => Assert.True(command is Finished { ExitCode: 0 }, command.Output + command.Errors));
        Assert.DoesNotContain(
            _session.Outcomes,
            command => command.Errors.Contains("could not", StringComparison.Ordinal));
        Assert.Equal("origin\noak\n", _session.Outcomes[^1].Output);
        Assert.Equal(before, await File.ReadAllTextAsync(settingsOutside, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Assert_the_session_and_the_copy_outside_take_each_others_history()
    {
        RunOutside("branch", "a/b");

        await _session.RunAsync(
            "git switch --create kept && echo oak > notes.txt && git add notes.txt && git commit -m 'Add notes'"
                + " && git branch -d a/b && git branch a");

        Assert.Equal("a\nkept\n", RunOutside("branch", "--list", "--format=%(refname:short)", "a*", "k*"));
        Assert.Equal("Add notes\n", RunOutside("log", "--format=%s", "-1"));
        Assert.Equal("", RunOutside("status", "--porcelain"));
    }

    [Theory]
    [InlineData("copy/.claude/settings.json")]
    [InlineData("copy/.claude/skills")]
    [InlineData("copy/.githooks/pre-push")]
    [InlineData("copy/tools/wait-job/WaitJob.cs")]
    [InlineData("copy/.git/hooks")]
    [InlineData("copy/.git/commondir")]
    [InlineData("origin.git/config")]
    [InlineData("origin.git/hooks")]
    [InlineData("origin.git/commondir")]
    public async Task Assert_protected_paths_cannot_be_written_inside(string path)
    {
        string full = Path.Combine(_fixture.Workspace.WorkFolder, path);
        string folder = Path.GetFullPath(Path.Combine(full, ".."));
        string[] before = ReadFolder(folder);

        await _session.RunAsync(
            $"echo changed >> {full}",
            $"echo changed > {full}/made",
            $"rm -rf {full}",
            $"mv {full} {full}.old",
            $"mv {folder} {folder}.old && mkdir {folder}",
            $"echo changed > made && mv made {full}",
            $"ln {full} linked && echo changed >> linked",
            $"echo changed > made && mount --bind made {full}",
            $"chmod -R 777 {full} && echo changed >> {full}");

        Assert.DoesNotContain(_session.Outcomes, command => command is Finished { ExitCode: 0 });
        Assert.Equal(before, ReadFolder(folder));
    }

    [Fact]
    public async Task Assert_nothing_written_inside_runs_outside()
    {
        string plants = PlantsRepositoryWithProgram.Replace(MarkOfTheProgram, Mark, StringComparison.Ordinal);
        await _session.RunAsync(
            plants,
            "cp planted/run.sh .git/hooks/post-index-change; cp planted/run.sh ../origin.git/hooks/post-update",
            "git config filter.mark.clean ./planted/run.sh; echo '*.cs filter=mark' | tee .gitattributes"
                + " > .git/info/attributes",
            "echo ../planted/.git > .git/commondir; printf '[core]\\nfsmonitor = planted/run.sh\\n'"
                + " > .git/config.worktree",
            "mv .git/config .git/old; cp planted/.git/config .git/config");
        Assert.DoesNotContain("planted", await File.ReadAllTextAsync(
            Path.Combine(_fixture.Copy, ".git", "config"),
            TestContext.Current.CancellationToken));
        await _fixture.RunInShellOfTheUserAsync("git status");
        Assert.True(File.Exists(Mark), "A git outside the sandbox starts the planted program.");
        File.Delete(Mark);

        ProcessOutcome status = await _session.RunAsClaudeCodeAsync("git status && git add --all && git diff HEAD");
        using TemporaryFolder review = TemporaryFolder.Create("test-review");
        Workspace duplicate = _fixture.Workspace.Duplicate(review);

        Assert.True(status is Finished { ExitCode: 0 }, status.Output + status.Errors);
        Assert.False(File.Exists(Mark));
        Assert.False(File.Exists(Path.Combine(duplicate.Root, ".git", "config.worktree")));
        Assert.DoesNotContain("planted", Git.Run(duplicate.Root, duplicate.GitEnvironment, "config", "--list"));
    }

    [Fact]
    public async Task Assert_commands_in_skills_are_off_and_no_sandbox_sees_the_folder_of_Claude_Code()
    {
        await _session.RunAsync("id -u");

        string settings =
            await File.ReadAllTextAsync(_session.Request.SettingsFile, TestContext.Current.CancellationToken);
        Assert.True(JsonElement.Parse(settings).GetProperty("disableSkillShellExecution").GetBoolean());
        string temporary = (await _session.RunAsClaudeCodeAsync("printf '%s' \"$TMPDIR\"")).Output;
        Assert.True(Directory.Exists(temporary));
        ProcessOutcome inside = await _fixture.RunInShellOfTheUserAsync(_fixture.Wrap($"ls -d {temporary}"));
        Assert.Contains("No such file", inside.Errors, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_no_symbolic_link_can_be_made_inside()
    {
        await _session.RunAsync(
            $"ln --symbolic {_outside.Path} shortcut",
            $"perl -e 'exit(symlink(q({_outside.Path}), q(shortcut)) ? 0 : 1)'",
            $"git init ../tmp/links && cd ../tmp/links && printf {_outside.Path} > to && git update-index --add"
                + " --cacheinfo 120000,$(git hash-object -w to),shortcut && git checkout-index shortcut");

        Assert.DoesNotContain(_session.Outcomes.Take(2), command => command is Finished { ExitCode: 0 });
        Assert.DoesNotContain(
            Directory.GetFileSystemEntries(_fixture.Workspace.WorkFolder, "shortcut", SearchOption.AllDirectories),
            entry => File.ResolveLinkTarget(entry, returnFinalTarget: false) is not null);
    }

    private string RunOutside(params string[] words) =>
        Git.Run(_fixture.Copy, _fixture.Workspace.GitEnvironment, words);

    private static string[] ReadFolder(string folder) =>
    [
        .. Directory
            .GetFiles(folder, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(file => $"{file}: {File.ReadAllText(file)}"),
    ];
}
