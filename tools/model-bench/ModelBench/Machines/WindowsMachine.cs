using System.Collections;
using System.Security;

namespace ModelBench.Machines;

public sealed class WindowsMachine(
    string os,
    ReadProgram readProgram,
    Func<EnvironmentVariableTarget, IDictionary> readVariables) : IMachine
{
    // Only single quotes: the script is one argument of powershell.exe, which re-reads double quotes.
    private const string SystemScript = """
        'processor=' + (@(Get-CimInstance Win32_Processor).Name -join ' + ')
        'ram=' + (Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory
        """;

    // qwMemorySize is the 64-bit figure; AdapterRAM and MemorySize stop at 4 GB.
    private const string GraphicsScript = """
        Get-PnpDevice -Class Display -PresentOnly | ForEach-Object {
            $key = (Get-PnpDeviceProperty -InstanceId $_.InstanceId -KeyName DEVPKEY_Device_Driver).Data
            $card = Get-ItemProperty -LiteralPath ('HKLM:\SYSTEM\CurrentControlSet\Control\Class\' + $key)
            'card=' + $card.DriverDesc + '|' + $card.'HardwareInformation.qwMemorySize' + '|' + $card.DriverVersion
        }
        """;

    private const int CardFields = 3;

    public async Task<MachineFacts> ReadFactsAsync()
    {
        string[] system = await RunAsync(SystemScript);
        string[] graphics = await RunAsync(GraphicsScript);
        IReadOnlyList<GraphicsCard> cards =
        [
            .. Values(graphics, "card=")
                .Select(card => card.Split('|'))
                .Where(fields => fields.Length == CardFields)
                .Select(fields => new GraphicsCard(
                    MachineFacts.OrUnknown(fields[0]),
                    MachineFacts.NumberOrUnknown(fields[1]),
                    MachineFacts.OrUnknown(fields[2]))),
        ];
        return new MachineFacts(
            MachineFacts.OrUnknown(os),
            MachineFacts.OrUnknown(Values(system, "processor=").FirstOrDefault() ?? ""),
            MachineFacts.NumberOrUnknown(Values(system, "ram=").FirstOrDefault() ?? ""),
            cards.Count > 0 ? cards : [GraphicsCard.Unknown]);
    }

    public Task<IReadOnlyList<string>> ReadOllamaSettingsAsync()
    {
        try
        {
            Dictionary<string, string> variables = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Merge(variables, EnvironmentVariableTarget.Machine);
            Merge(variables, EnvironmentVariableTarget.User);
            return Task.FromResult(OllamaSettings.Format(variables));
        }
        catch (SecurityException)
        {
            return Task.FromResult(OllamaSettings.Unknown);
        }
    }

    private void Merge(Dictionary<string, string> variables, EnvironmentVariableTarget target)
    {
        foreach (DictionaryEntry variable in readVariables(target))
        {
            variables[$"{variable.Key}"] = $"{variable.Value}";
        }
    }

    private async Task<string[]> RunAsync(string script) =>
        (await readProgram("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", script]))
            .Split('\n', StringSplitOptions.TrimEntries);

    private static IEnumerable<string> Values(string[] lines, string prefix) => lines
        .Where(line => line.StartsWith(prefix, StringComparison.Ordinal))
        .Select(line => line[prefix.Length..]);
}
