using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class ScreenTests
{
    [Fact]
    public async Task Assert_the_screen_without_skills_is_no_option()
    {
        ExitCode exitCode = await CallAsync("--wrappers", "claude", "--models", "gpt-oss:20b");

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains("take no --wrappers:", _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    [Theory]
    [InlineData("--wrappers-skills claude --models haiku", "A Claude model is refused")]
    [InlineData("--finals claude,opencode --models gpt-oss:20b,sonnet@low", "A Claude model is refused")]
    [InlineData("--wrappers-skills claude", "no local model is picked by default")]
    [InlineData("--models gpt-oss:20b", "--models needs --wrappers-skills or --finals")]
    [InlineData("--wrappers-skills claude --models gpt-oss:20b qwen3:8b", "take no qwen3:8b")]
    [InlineData("--wrappers-skills claude --models gpt-oss:20b --repeats 3", "take no --repeats")]
    [InlineData("--wrappers-skills claude --models gpt-oss:20b@think", "Thinking is off")]
    [InlineData("--finals claude,opencode --models gpt-oss:20b@think", "Thinking is off")]
    [InlineData("--finals claude --wrappers-skills claude --models gpt-oss:20b", "one stage at a time")]
    [InlineData("--wrappers-skills claude --models gpt-oss:20b --builds local", "Not possible with --builds local")]
    [InlineData("--finals claude,opencode --models gpt-oss:20b --builds bwrap", "Not possible with --builds bwrap")]
    public async Task Assert_a_call_the_stage_cannot_make_is_refused(string arguments, string refusal)
    {
        ExitCode exitCode = await CallAsync(arguments.Split(' '));

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains(refusal, _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    [Theory]
    [InlineData("--wrappers-skills")]
    [InlineData("--finals")]
    public async Task Assert_a_stage_call_for_a_screen_ticket_without_a_spec_stops_and_names_it(string stage)
    {
        MockTemplate.Write(_repository.Files);
        string name = ScreenTickets.Names[0];
        File.Delete(Ticket.ReadAll(_repository.Files.BenchFolder).Single(ticket => ticket.Name == name).SpecFile);

        ExitCode exitCode = await CallAsync(stage, "claude", "--models", "gpt-oss:20b");

        Assert.Equal(ExitCode.Stopped, exitCode);
        Assert.Contains($"approved spec (spec.md) for: {name}", _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    [Theory]
    [InlineData("--wrappers-skills")]
    [InlineData("--finals")]
    public async Task Assert_it_is_refused_while_skills_are_not_built_for_a_named_wrapper(string stage)
    {
        ExitCode exitCode = await CallAsync(
            MockSkillsLaunches.WithoutQwen,
            stage, "claude,qwen", "--models", "gpt-oss:20b");

        Assert.Equal(ExitCode.WrongCall, exitCode);
        Assert.Contains("skills in the wrapper qwen", _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_sessions.Requests);
    }

    [Fact]
    public void Assert_a_setup_without_a_wrapper_uses_the_recorded_winner_else_claude_code()
    {
        string[] arguments = [LocalSetup, "--results", ResultsFolder];
        Setup unrecorded = Assert.Single(CommandLine.Parse(arguments, _repository.Files).Setups);
        WriteRecord(StageRecords.WinnerFile, "qwen\n");

        Setup recorded = Assert.Single(CommandLine.Parse(arguments, _repository.Files).Setups);

        Assert.Equal(Wrapper.ClaudeCode, unrecorded.LocalWrapper);
        Assert.Equal(Wrapper.Qwen, recorded.LocalWrapper);
        FormatException refused = Assert.Throws<FormatException>(
            () => CommandLine.Parse(arguments, _repository.Files, MockSkillsLaunches.WithoutQwen));
        Assert.Contains("skills in the wrapper qwen", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_setup_without_a_wrapper_ignores_an_old_winner_file()
    {
        WriteRecord("winner.txt", "opencode\n");

        Setup setup = Assert.Single(
            CommandLine.Parse([LocalSetup, "--results", ResultsFolder], _repository.Files).Setups);

        Assert.Equal(Wrapper.ClaudeCode, setup.LocalWrapper);
    }

    [Fact]
    public void Assert_a_damaged_winner_file_stops_a_run_that_needs_it_and_names_the_file()
    {
        string winnerFile = Path.Combine(ResultsFolder, StageRecords.WinnerFile);
        TestFile.Write(winnerFile, "not-a-wrapper\n");

        FormatException refused = Assert.Throws<FormatException>(
            () => CommandLine.Parse([LocalSetup, "--results", ResultsFolder], _repository.Files));

        Assert.Contains(winnerFile, refused.Message, StringComparison.Ordinal);
        Assert.Contains("Delete the file", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_damaged_winner_file_does_not_stop_a_claude_setup_that_needs_no_winner()
    {
        WriteRecord(StageRecords.WinnerFile, "not-a-wrapper\n");
        string[] arguments = ["haiku+skills", "--results", ResultsFolder];

        Setup setup = Assert.Single(CommandLine.Parse(arguments, _repository.Files).Setups);

        Assert.Equal(Wrapper.ClaudeCode, setup.LocalWrapper);
    }

    private Task<ExitCode> CallAsync(params string[] arguments) => CallAsync(SkillsLaunches.Usual, arguments);

    private Task<ExitCode> CallAsync(SkillsLaunches skillsLaunches, params string[] arguments) =>
        MockCommandLine.Create(_sessions, _output, skillsLaunches)
            .RunAsync(arguments, _repository.Files.ProjectFolder);
}
