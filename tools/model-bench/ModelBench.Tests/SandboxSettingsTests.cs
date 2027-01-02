using System.Runtime.Versioning;
using ModelBench.Sandbox;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

[UnsupportedOSPlatform("windows")]
public sealed class SandboxSettingsTests : IDisposable
{
    private readonly MockSbx _sbx;

    public SandboxSettingsTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The mock sbx is a shell script.");
        _sbx = new MockSbx();
    }

    public void Dispose() => _sbx.Dispose();

    [Fact]
    public async Task Assert_settings_that_are_both_off_are_not_named() => Assert.Empty(await DescribeOpenAsync());

    [Theory]
    [InlineData(SandboxSettings.Browser, "true")]
    [InlineData(SandboxSettings.Browser, "")]
    [InlineData(SandboxSettings.SshAgent, "true")]
    [InlineData(SandboxSettings.SshAgent, "false (default: true)")]
    public async Task Assert_only_a_setting_that_is_open_or_unreadable_is_named_with_its_command(
        string setting,
        string answer)
    {
        _sbx.Set(setting, answer);

        string open = await DescribeOpenAsync();

        Assert.EndsWith($"Set them with:\nsbx settings set {setting} false\nsbx daemon restart", open);
    }

    [Fact]
    public async Task Assert_settings_that_sbx_does_not_give_are_named_with_the_reason()
    {
        _sbx.Refuse("settings get", exitCode: 1);

        string open = await DescribeOpenAsync();

        Assert.Contains("refused: settings get", open);
        Assert.Contains($"sbx settings set {SandboxSettings.Browser} false", open);
        Assert.Contains($"sbx settings set {SandboxSettings.SshAgent} false", open);
    }

    private Task<string> DescribeOpenAsync() => SandboxSettings.DescribeOpenAsync(_sbx.CreateProgram());
}
