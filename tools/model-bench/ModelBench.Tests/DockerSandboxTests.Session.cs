using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class DockerSandboxTests
{
    private string MakeRuleCall => $"policy allow network localhost:{_sbx.Port} --sandbox {Assert.Single(ListNames())}";

    private string[] EndCalls =>
    [
        $"policy rm network --sandbox {Assert.Single(ListNames())} --resource localhost:{_sbx.Port} --force",
        $"rm {Assert.Single(ListNames())} --force",
    ];

    [Fact]
    public async Task Assert_a_session_gets_a_rule_for_its_own_sandbox_that_ends_with_it()
    {
        Ran run = Assert.IsType<Ran>(await RunSessionAsync("exit 7"));

        Assert.Equal(new Finished(ExitCode: 7, Output: "", Errors: ""), run.Outcome);
        string[] calls = [.. _sbx.Calls.SkipWhile(call => !call.StartsWith("create ", StringComparison.Ordinal))];
        Assert.Equal(MakeRuleCall, calls[1]);
        Assert.Equal(EndCalls, calls[^2..]);
    }

    [Fact]
    public async Task Assert_the_rule_of_a_session_goes_too_when_the_check_of_its_sandbox_fails()
    {
        _sbx.Refuse("policy ls", exitCode: 1);

        Assert.IsType<Lost>(await RunSessionAsync("true"));

        Assert.Equal(EndCalls, _sbx.Calls.TakeLast(2));
    }

    [Fact]
    public async Task Assert_a_session_counts_when_its_rule_cannot_be_removed()
    {
        _sbx.Refuse("policy rm", exitCode: 1);

        Assert.IsType<Ran>(await RunSessionAsync("true"));
    }

    [Fact]
    public async Task Assert_no_session_starts_without_its_rule()
    {
        _sbx.Refuse("policy allow", exitCode: 1);

        Lost lost = Assert.IsType<Lost>(await RunSessionAsync("true"));

        Assert.Contains("refused: policy allow", lost.Why, StringComparison.Ordinal);
        Assert.Empty(ListCalls("exec "));
    }

    [Fact]
    public async Task Assert_a_build_gets_no_rule()
    {
        await RunScriptAsync("true", Generous);

        Assert.All(ListCalls("policy "), call => Assert.StartsWith("policy ls ", call, StringComparison.Ordinal));
    }

    private async Task<SandboxRun> RunSessionAsync(string script)
    {
        using MockProxyPort proxy = MockProxyPort.AnswerOnce(_sbx.Port, "200 OK");
        return await new DockerSandbox(_sbx.CreateProgram(), TemplateName, ["AGENTS.md"]).RunAsync(
            new SandboxSpec(SharedFolder, new ProxyOnly(_sbx.Port)),
            CreateCommand(script, Generous));
    }
}
