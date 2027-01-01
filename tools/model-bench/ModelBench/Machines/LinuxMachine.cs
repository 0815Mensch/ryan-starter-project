using System.Globalization;

namespace ModelBench.Machines;

// Every path is read under the root folder, which is "/" outside the tests.
public sealed class LinuxMachine(string root, string os, ReadProgram readProgram) : IMachine
{
    private const long BytesPerKibibyte = 1024;

    public async Task<MachineFacts> ReadFactsAsync() => new MachineFacts(
        MachineFacts.OrUnknown(os),
        MachineFacts.OrUnknown(ReadField("proc/cpuinfo", "model name")),
        ReadRam(),
        await new LinuxGraphics(root, readProgram).ReadAsync());

    public Task<IReadOnlyList<string>> ReadOllamaSettingsAsync() =>
        new LinuxOllamaSettings(root, readProgram).ReadAsync();

    private string ReadRam() =>
        long.TryParse(
            ReadField("proc/meminfo", "MemTotal").Split(' ')[0],
            CultureInfo.InvariantCulture,
            out long kibibytes)
            ? (kibibytes * BytesPerKibibyte).ToString(CultureInfo.InvariantCulture)
            : MachineFacts.UnknownText;

    private string ReadField(string file, string name)
    {
        string[] lines = SystemFile.Read(Path.Combine(root, file)).Split('\n');
        string line = Array.Find(lines, line => line.StartsWith(name, StringComparison.Ordinal)) ?? "";
        return line[(line.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim();
    }
}
