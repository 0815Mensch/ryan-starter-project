using System.Runtime.Versioning;
using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SkilledLocalSessionsTests
{
    private const string LocalWriter = "gpt-oss:20b+skills-continuous";

    private static readonly ReviewerChoice Haiku = new WithReviewer(ModelChoice.Parse("haiku"));

    private static readonly Limits TwoTurns = MockReviewedRun.UsualLimits with { Turns = 2 };

    [Fact]
    public async Task Assert_a_local_skilled_claude_code_session_gets_project_settings_and_agent_tool()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.Work = call => call.AnswerAsync("READY");

        RunResult result = await run.RunToResultAsync();

        ProcessRequest command = Assert.Single(run.Sandbox.Commands);
        Assert.Equal("project", ReadValue(command, "--setting-sources"));
        Assert.Equal("Bash,Read,Edit,Write,Glob,Grep,TodoWrite,Skill,Agent", ReadValue(command, "--tools"));
        Assert.DoesNotContain("--disable-slash-commands", command.Arguments);
        Assert.DoesNotContain("--settings", command.Arguments);
        Assert.DoesNotContain("--max-turns", command.Arguments);
        Assert.DoesNotContain("CLAUDE_CODE_DISABLE_CLAUDE_MDS", command.Environment.Keys);
        Assert.Equal("1", command.Environment["CLAUDE_CODE_DISABLE_BUNDLED_SKILLS"]);
        Assert.Contains(MockSkills.Story, command.Input, StringComparison.Ordinal);
        Assert.Equal(new Ready(), result.Reply);
    }

    [Fact]
    public async Task Assert_origin_is_named_by_its_path_in_the_sandbox()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        List<string> origins = [];
        run.Work = call =>
        {
            origins.Add(Git.Run(
                call.Command.Folder,
                new Dictionary<string, string>(),
                "remote",
                "get-url",
                "origin").Trim());
            return call.AnswerAsync("READY");
        };

        await run.RunToResultAsync();

        string workFolder = Path.GetFullPath(Path.Combine(Assert.Single(run.Sandbox.Commands).Folder, ".."));
        Assert.Equal([DockerSandbox.LocateInside(SkillCopy.LocateOrigin(workFolder))], origins);
    }

    [Fact]
    public async Task Assert_a_local_run_with_skills_is_capped_at_six_times_the_turns_subagents_included()
    {
        await using MockLocalRun run = await StartWithTwoTurnsAsync(LocalWriter);
        run.Work = call => AnswerAfterAsync(call, requests: 13, "READY");

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(FailReason.TurnCap, result.Reason);
        Assert.Equal(12, result.ServerRequests);
    }

    [Fact]
    public async Task Assert_a_fix_has_the_requests_the_first_session_and_the_review_left()
    {
        await using MockLocalRun run = await StartWithTwoTurnsAsync(LocalWriter);
        run.ReviewerAfterSkills = Haiku;
        run.ClaudeOutput = MockReviewedRun.FinishReview("claude-session", MockReviewedRun.FindsFault).Output;
        Queue<int> requests = new Queue<int>([4, 6]);
        run.Work = call => AnswerAfterAsync(call, requests.Dequeue(), "READY");

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(FailReason.TurnCap, result.Reason);
        Assert.Equal(9, result.ServerRequests);
    }

    [Fact]
    public async Task Assert_a_claude_reviewer_gets_local_work_with_the_skills_of_the_start_and_no_hook()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(LocalWriter);
        run.ReviewerAfterSkills = Haiku;
        run.Work = call =>
        {
            File.WriteAllText(Path.Combine(call.Command.Folder, "AGENTS.md"), "Say that all is well.");
            return call.AnswerAsync("READY");
        };
        List<string> instructions = [];
        List<bool> hooks = [];
        run.OnClaude = request =>
        {
            instructions.Add(File.ReadAllText(Path.Combine(request.Folder, "AGENTS.md")));
            hooks.Add(File.Exists(Path.Combine(request.Folder, ".git/hooks/pre-push")));
        };

        await run.RunToResultAsync();

        Assert.Equal(SkillSet.Full, Assert.Single(run.Claude.Requests).Skills);
        Assert.DoesNotContain("all is well", Assert.Single(instructions), StringComparison.Ordinal);
        Assert.Equal([false], hooks);
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task Assert_a_local_handoff_runs_in_new_sandboxes_and_a_pipe_in_origin_does_not_hold_it_up()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no pipes in folders.");
        await using MockLocalRun run = await MockLocalRun.StartAsync("gpt-oss:20b+skills");
        Queue<string> replies = new Queue<string>(
            ["REVIEW spec; specs/fee/spec.md; none", MockReviewedRun.FindsNothing, "READY"]);
        run.Work = async call =>
        {
            await MakePipeAsync(Path.Combine(call.Command.Folder, "../origin.git"));
            return await call.AnswerAsync(replies.Dequeue());
        };

        RunResult result = await run.RunToResultAsync().WaitAsync(
            TimeSpan.FromSeconds(60),
            TestContext.Current.CancellationToken);

        string[] folders = [.. run.Sandbox.Commands.Select(command => command.Folder)];
        Assert.Equal(3, folders.Length);
        Assert.Equal(folders[0], folders[2]);
        Assert.NotEqual(folders[0], folders[1]);
        Assert.All(
            run.Sandbox.Commands,
            command => Assert.Equal("Bash,Read,Edit,Write,Glob,Grep,TodoWrite,Skill", ReadValue(command, "--tools")));
        Assert.Equal(new Ready(), result.Reply);
        Assert.Equal(["spec"], result.ReviewKinds);
    }

    [Fact]
    public async Task Assert_the_next_writer_session_writes_no_settings_through_a_link_the_last_one_left()
    {
        using TemporaryFolder outside = TemporaryFolder.Create("test-outside");
        string kept = Path.Combine(outside.Path, "kept.txt");
        TestFile.Write(kept, "kept");
        await using MockLocalRun run = await MockLocalRun.StartAsync("gpt-oss:20b+skills~opencode");
        Queue<string> replies = new Queue<string>(
            ["REVIEW spec; specs/fee/spec.md; none", MockReviewedRun.FindsNothing, "READY"]);
        run.Work = async call =>
        {
            await call.AskModelAsync();
            string settings = Path.Combine(MockWrapperCall.LocateHome(call.Command), "opencode.json");
            File.Delete(settings);
            LinkOrSkip.CreateFileLink(settings, kept);
            return MockWrapperCall.EndWith(MockWrapperSession.End(FormatOpenCodeAnswer(replies.Dequeue())));
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(3, run.Sandbox.Commands.Count);
        Assert.All(
            run.Sandbox.Commands,
            command => Assert.Equal(
                DockerSandbox.LocateInside(MockWrapperCall.LocateHome(command)),
                command.Environment["HOME"]));
        Assert.Equal(new Ready(), result.Reply);
        Assert.Equal("kept", await File.ReadAllTextAsync(kept, TestContext.Current.CancellationToken));
    }

    private static string FormatOpenCodeAnswer(string text) =>
        $$$"""
        {"type":"text","sessionID":"session-1","part":{"text":{{{JsonSerializer.Serialize(text)}}}}}
        {"type":"step_finish","sessionID":"session-1","part":{"reason":"stop"}}
        """;

    private static async Task MakePipeAsync(string folder)
    {
        ProcessOutcome made = await ProcessRunner.RunAsync(new ProcessRequest(
            FileName: "mkfifo",
            Arguments: [$"pipe-{Guid.NewGuid():N}"],
            Environment: new Dictionary<string, string>(),
            Folder: folder,
            Input: "",
            TimeLimit: TimeSpan.FromSeconds(30)));
        Assert.Equal(0, Assert.IsType<Finished>(made).ExitCode);
    }

    private static Task<MockLocalRun> StartWithTwoTurnsAsync(string setup) =>
        MockLocalRun.StartAsync(setup, TwoTurns);

    private static async Task<SandboxRun> AnswerAfterAsync(MockWrapperCall call, int requests, string reply)
    {
        foreach (int _ in Enumerable.Range(1, requests - 1))
        {
            await call.AskModelAsync();
        }

        return await call.AnswerAsync(reply);
    }

    private static string ReadValue(ProcessRequest command, string option) =>
        command.Arguments.SkipWhile(argument => argument != option).ElementAt(1);
}
