using System.Globalization;
using ModelBench.Running;

namespace ModelBench;

internal static class ValueOptions
{
    public const string Ticket = "--ticket";

    public const string Repeats = "--repeats";

    private const int LargestNumber = 10_000;

    private static readonly Dictionary<string, Func<RunCommand, string, RunCommand>> Options =
        new Dictionary<string, Func<RunCommand, string, RunCommand>>(StringComparer.Ordinal)
        {
            [Ticket] = (command, value) => command with { TicketNames = [.. command.TicketNames, value] },
            [Repeats] = (command, value) => command with { Repeats = ParseNumber(value) },
            [SharedOptions.MaxTurns] = (command, value) =>
                command with { Limits = command.Limits with { Turns = ParseNumber(value) } },
            [SharedOptions.SessionMinutes] = (command, value) =>
                command with { Limits = command.Limits with { SessionMinutes = ParseNumber(value) } },
            [SharedOptions.BuildMinutes] = (command, value) =>
                command with { Limits = command.Limits with { BuildMinutes = ParseNumber(value) } },
            [SharedOptions.Builds] = (command, value) => command with { Builds = BuildPlaces.Parse(value) },
            [SharedOptions.Results] = (command, value) => command with { ResultsFolder = ParseResultsFolder(value) },
        };

    public static RunCommand Apply(RunCommand command, string name, Queue<string> left) =>
        Options.TryGetValue(name, out Func<RunCommand, string, RunCommand>? set)
            ? set(command, ReviewCall.ReadValue(name, left)) : throw new FormatException($"Unknown option: {name}");

    private static int ParseNumber(string text) =>
        int.TryParse(text, CultureInfo.InvariantCulture, out int number) && number is > 0 and <= LargestNumber
            ? number
            : throw new FormatException($"Not a whole number from 1 to {LargestNumber}: {text}");

    private static string ParseResultsFolder(string text)
    {
        string folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(text));
        return Path.GetFileName(folder) == ResultStore.FolderName
            ? folder
            : throw new FormatException($"The results folder must be named {ResultStore.FolderName}: {text}");
    }
}
