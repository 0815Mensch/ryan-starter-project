using ModelBench.Copies;
using ModelBench.Machines;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class LinuxMachineTests : IDisposable
{
    private const string Kernel = "6.18.0";

    private readonly TemporaryFolder _root = TemporaryFolder.Create("mock-linux");

    private readonly Dictionary<string, string> _programs = [];

    [Fact]
    public async Task Assert_the_facts_are_read_from_proc_and_sys()
    {
        Write("proc/cpuinfo", "processor\t: 0\nmodel name\t: Test CPU @ 3.50GHz\n");
        Write("proc/meminfo", "MemTotal:       16473216 kB\nMemFree: 12 kB\n");
        Write("proc/sys/kernel/osrelease", $"{Kernel}\n");
        WriteCard("card0", "DRIVER=amdgpu\nPCI_ID=1002:73BF\n");
        Write("sys/class/drm/card0/device/mem_info_vram_total", "17163091968\n");
        Write("sys/class/drm/card0-DP-1/status", "connected\n");

        MachineFacts facts = await Machine().ReadFactsAsync();

        Assert.Equal("Test Linux 1", facts.Os);
        Assert.Equal("Test CPU @ 3.50GHz", facts.Processor);
        Assert.Equal("16868573184", facts.RamBytes);
        Assert.Equal([new GraphicsCard("PCI 1002:73BF", "17163091968", $"amdgpu {Kernel}")], facts.GraphicsCards);
    }

    [Fact]
    public async Task Assert_an_nvidia_card_is_read_from_nvidia_smi()
    {
        WriteCard("card0", "DRIVER=nvidia\nPCI_ID=10DE:2684\n");
        _programs["nvidia-smi"] = "Test GeForce 4090, 24564, 550.54.14\n";

        MachineFacts facts = await Machine().ReadFactsAsync();

        GraphicsCard card = new GraphicsCard("Test GeForce 4090", "25757220864", "nvidia 550.54.14");
        Assert.Equal([card], facts.GraphicsCards);
    }

    [Fact]
    public async Task Assert_a_card_whose_program_fails_keeps_unknown_vram()
    {
        WriteCard("card0", "DRIVER=nvidia\nPCI_ID=10DE:2684\n");
        Write("sys/module/nvidia/version", "550.54.14\n");

        MachineFacts facts = await Machine().ReadFactsAsync();

        Assert.Equal([new GraphicsCard("PCI 10DE:2684", "unknown", "nvidia 550.54.14")], facts.GraphicsCards);
    }

    [Fact]
    public async Task Assert_a_machine_without_anything_to_read_is_unknown()
    {
        MachineFacts facts = await new LinuxMachine(_root.Path, os: "", MockMachine.Programs([])).ReadFactsAsync();

        Assert.Equal(MachineFacts.Unknown.Os, facts.Os);
        Assert.Equal(MachineFacts.Unknown.Processor, facts.Processor);
        Assert.Equal(MachineFacts.Unknown.RamBytes, facts.RamBytes);
        Assert.Equal(MachineFacts.Unknown.GraphicsCards, facts.GraphicsCards);
    }

    [Fact]
    public async Task Assert_the_settings_of_the_running_server_are_read()
    {
        Write("proc/7/cmdline", "/usr/local/bin/ollama\0runner\0");
        Write("proc/7/environ", "OLLAMA_NUM_PARALLEL=9\0");
        Write("proc/8/cmdline", "/usr/local/bin/ollama\0serve\0");
        Write("proc/8/environ", "PATH=/usr/bin\0OLLAMA_KV_CACHE_TYPE=q8_0\0");

        Assert.Equal(["OLLAMA_KV_CACHE_TYPE=q8_0"], await Machine().ReadOllamaSettingsAsync());
    }

    [Fact]
    public async Task Assert_the_service_settings_stand_in_for_an_unreadable_server()
    {
        Write("proc/8/cmdline", "ollama\0serve\0");
        _programs["systemctl show ollama"] =
            "LoadState=loaded\nEnvironment=PATH=/usr/bin OLLAMA_HOST=0.0.0.0 \"OLLAMA_MODELS=/a b\"\n";

        IReadOnlyList<string> settings = await Machine().ReadOllamaSettingsAsync();

        Assert.Equal(["OLLAMA_HOST=0.0.0.0", "OLLAMA_MODELS=/a b"], settings);
    }

    [Theory]
    [InlineData("")]
    [InlineData("LoadState=not-found\nEnvironment=\n")]
    public async Task Assert_settings_without_a_server_or_service_are_unknown(string answer)
    {
        _programs["systemctl show ollama"] = answer;

        Assert.Equal(OllamaSettings.Unknown, await Machine().ReadOllamaSettingsAsync());
    }

    [Fact]
    public async Task Assert_no_setting_is_an_empty_list()
    {
        _programs["systemctl show ollama"] = "LoadState=loaded\nEnvironment=\n";

        Assert.Empty(await Machine().ReadOllamaSettingsAsync());
    }

    [Fact]
    public async Task Assert_settings_of_a_service_with_an_environment_file_are_unknown()
    {
        _programs["systemctl show ollama"] =
            "LoadState=loaded\nEnvironment=OLLAMA_HOST=0.0.0.0\nEnvironmentFiles=/etc/ollama (ignore_errors=no)\n";

        Assert.Equal(OllamaSettings.Unknown, await Machine().ReadOllamaSettingsAsync());
    }

    public void Dispose() => _root.Dispose();

    private LinuxMachine Machine() => new LinuxMachine(_root.Path, "Test Linux 1", MockMachine.Programs(_programs));

    private void WriteCard(string card, string uevent) => Write($"sys/class/drm/{card}/device/uevent", uevent);

    private void Write(string file, string text)
    {
        string path = Path.Combine(_root.Path, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? "");
        File.WriteAllText(path, text);
    }
}
