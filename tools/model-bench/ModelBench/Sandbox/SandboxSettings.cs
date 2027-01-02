using ModelBench.Sessions;

namespace ModelBench.Sandbox;

public static class SandboxSettings
{
    public const string Browser = "browser.enabled";

    public const string SshAgent = "ssh.agentForwardingEnabled";

    private const string Off = "false";

    private static readonly string[] MustBeOff = [Browser, SshAgent];

    public static async Task<string> DescribeOpenAsync(SandboxProgram program)
    {
        Setting[] settings = await Task.WhenAll(MustBeOff.Select(name => ReadAsync(program, name)));
        Setting[] open = [.. settings.Where(setting => !setting.IsOff)];
        if (open.Length == 0)
        {
            return "";
        }

        IEnumerable<string> answers = open.Select(
            setting => $"{setting.Name} gave: {SandboxProgram.Describe(setting.Answer)}");
        IEnumerable<string> commands = open.Select(setting => $"sbx settings set {setting.Name} {Off}");
        return string.Join(
            '\n',
            [
                "A sandbox must reach neither the browser nor the SSH agent of the computer, "
                    + $"so these settings of sbx must be {Off}:",
                .. answers,
                "Set them with:",
                .. commands,
                "sbx daemon restart",
            ]);
    }

    private static async Task<Setting> ReadAsync(SandboxProgram program, string name) =>
        new Setting(name, await program.RunAsync(["settings", "get", name]));

    private sealed record Setting(string Name, ProcessOutcome Answer)
    {
        public bool IsOff => Answer is Finished { ExitCode: 0 } finished && finished.Output.Trim() == Off;
    }
}
