using System.Collections;
using ModelBench.Machines;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class WindowsMachineTests
{
    private const string System = "Win32_Processor";

    private const string Display = "Get-PnpDevice";

    [Fact]
    public async Task Assert_the_facts_are_read_from_powershell()
    {
        Dictionary<string, string> answers = new Dictionary<string, string>
        {
            [System] = "processor=Test CPU 16-Core \r\nram=68630900736\r\n",
            [Display] = "card=Test GeForce 4090|25757220864|32.0.15.6094\r\ncard=Test Graphics|536870912|31.0.1\r\n",
        };

        MachineFacts facts = await Machine(answers).ReadFactsAsync();

        Assert.Equal("Test Windows 1", facts.Os);
        Assert.Equal("Test CPU 16-Core", facts.Processor);
        Assert.Equal("68630900736", facts.RamBytes);
        Assert.Equal(
            [
                new GraphicsCard("Test GeForce 4090", "25757220864", "32.0.15.6094"),
                new GraphicsCard("Test Graphics", "536870912", "31.0.1"),
            ],
            facts.GraphicsCards);
    }

    [Theory]
    [InlineData("card=Test Card||31.0.1\n")]
    [InlineData("card=Test Card|0 0 0 128|31.0.1\n")]
    public async Task Assert_a_card_without_the_full_vram_figure_is_unknown_there(string answer)
    {
        Dictionary<string, string> answers = new Dictionary<string, string> { [Display] = answer };

        MachineFacts facts = await Machine(answers).ReadFactsAsync();

        Assert.Equal([new GraphicsCard("Test Card", "unknown", "31.0.1")], facts.GraphicsCards);
    }

    [Fact]
    public async Task Assert_a_failed_or_late_call_leaves_the_facts_unknown()
    {
        MachineFacts facts = await Machine([]).ReadFactsAsync();

        Assert.Equal("unknown", facts.Processor);
        Assert.Equal("unknown", facts.RamBytes);
        Assert.Equal(MachineFacts.Unknown.GraphicsCards, facts.GraphicsCards);
    }

    [Fact]
    public async Task Assert_a_users_setting_wins_over_the_systems()
    {
        Dictionary<EnvironmentVariableTarget, Hashtable> variables =
            new Dictionary<EnvironmentVariableTarget, Hashtable>
            {
                [EnvironmentVariableTarget.Machine] = new Hashtable
                {
                    ["OLLAMA_NUM_PARALLEL"] = "4",
                    ["OLLAMA_MODELS"] = "D:\\models",
                },
                [EnvironmentVariableTarget.User] = new Hashtable { ["Ollama_Num_Parallel"] = "1" },
            };
        WindowsMachine machine = new WindowsMachine(os: "", MockMachine.Programs([]), target => variables[target]);

        IReadOnlyList<string> settings = await machine.ReadOllamaSettingsAsync();

        Assert.Equal(["OLLAMA_MODELS=D:\\models", "OLLAMA_NUM_PARALLEL=1"], settings);
    }

    private static WindowsMachine Machine(Dictionary<string, string> answers) =>
        new WindowsMachine("Test Windows 1", MockMachine.Programs(answers), _ => new Hashtable());
}
