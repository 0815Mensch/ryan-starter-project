using System.Globalization;
using System.Text.RegularExpressions;

namespace ModelBench.Machines;

internal sealed partial class LinuxGraphics(string root, ReadProgram readProgram)
{
    private const string NvidiaVendor = "10DE:";

    private const long BytesPerMebibyte = 1024 * 1024;

    private const int NvidiaFields = 3;

    private static readonly string[] NvidiaQuery =
        ["--query-gpu=name,memory.total,driver_version", "--format=csv,noheader,nounits"];

    public async Task<IReadOnlyList<GraphicsCard>> ReadAsync()
    {
        IReadOnlyList<GraphicsCard> nvidia = await ReadNvidiaAsync();
        IEnumerable<string> devices = SystemFile.ListFolders(Path.Combine(root, "sys/class/drm"))
            .Where(folder => CardName().IsMatch(Path.GetFileName(folder)))
            .Select(folder => Path.Combine(folder, "device"));
        IEnumerable<GraphicsCard> others =
            devices.Where(device => nvidia.Count == 0 || !IsNvidia(device)).Select(ReadCard);
        IReadOnlyList<GraphicsCard> cards = [.. others, .. nvidia];
        return cards.Count > 0 ? cards : [GraphicsCard.Unknown];
    }

    private static bool IsNvidia(string device) =>
        ReadEvent(device, "PCI_ID").StartsWith(NvidiaVendor, StringComparison.Ordinal);

    private async Task<IReadOnlyList<GraphicsCard>> ReadNvidiaAsync()
    {
        string answer = await readProgram("nvidia-smi", NvidiaQuery);
        return
        [
            .. answer.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(line => line.Split(", "))
                .Where(fields => fields.Length == NvidiaFields)
                .Select(fields => new GraphicsCard(
                    MachineFacts.OrUnknown(fields[0]), ToBytes(fields[1]), $"nvidia {fields[2]}")),
        ];
    }

    private GraphicsCard ReadCard(string device)
    {
        string id = ReadEvent(device, "PCI_ID");
        string name = SystemFile.Read(Path.Combine(device, "product_name"));
        string numbered = id.Length > 0 ? $"PCI {id}" : "";
        return new GraphicsCard(
            MachineFacts.OrUnknown(name.Length > 0 ? name : numbered),
            MachineFacts.NumberOrUnknown(SystemFile.Read(Path.Combine(device, "mem_info_vram_total"))),
            ReadDriver(ReadEvent(device, "DRIVER")));
    }

    private string ReadDriver(string driver)
    {
        string own = SystemFile.Read(Path.Combine(root, "sys/module", driver, "version"));
        string version = own.Length > 0 ? own : SystemFile.Read(Path.Combine(root, "proc/sys/kernel/osrelease"));
        return driver.Length > 0 && version.Length > 0 ? $"{driver} {version}" : MachineFacts.UnknownText;
    }

    private static string ReadEvent(string device, string name)
    {
        string prefix = $"{name}=";
        string[] lines = SystemFile.Read(Path.Combine(device, "uevent")).Split('\n');
        string line = Array.Find(lines, line => line.StartsWith(prefix, StringComparison.Ordinal)) ?? prefix;
        return line[prefix.Length..].Trim();
    }

    private static string ToBytes(string mebibytes) =>
        long.TryParse(mebibytes, CultureInfo.InvariantCulture, out long count)
            ? (count * BytesPerMebibyte).ToString(CultureInfo.InvariantCulture)
            : MachineFacts.UnknownText;

    [GeneratedRegex("^card[0-9]+$", RegexOptions.ExplicitCapture)]
    private static partial Regex CardName();
}
