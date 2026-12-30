using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class StageRecords(string resultsFolder)
{
    public const string WinnerFile = "winner.txt";

    public const string TwoBestFile = "two-best.txt";

    public Winners ReadWinners()
    {
        string file = Locate(WinnerFile);
        if (!File.Exists(file))
        {
            return Winners.NoneRecorded;
        }

        try
        {
            return Winners.NoneRecorded with { WithoutSkills = WrapperNames.Parse(File.ReadAllText(file).Trim()) };
        }
        catch (FormatException exception)
        {
            throw new FormatException(
                $"The recorded winner in \"{file}\" is damaged: {exception.Message}\n" +
                "Delete the file to go back to Claude Code.");
        }
    }

    public Setup[] CompleteSetups(IReadOnlyList<Setup> setups, BuildPlace place)
    {
        Winners recorded = setups.Any(setup => setup.Wrapper is NotNamed && setup.HasLocalRole)
            ? ReadWinners()
            : Winners.NoneRecorded;
        Setup[] complete = [.. setups.Select(setup => setup.Resolve(recorded)).Distinct()];
        string? refusal = complete
            .SelectMany(setup => new[] { setup.RefuseUnbuilt(), setup.RefusePlace(place) })
            .FirstOrDefault(refusal => refusal.Length > 0);
        return refusal is null ? complete : throw new FormatException(refusal);
    }

    public async Task SaveAsync(StageReportResult report)
    {
        Directory.CreateDirectory(resultsFolder);
        await File.WriteAllTextAsync(Locate(StageReport.FileName), report.Markdown);
        if (report.Winner is not Chosen winner)
        {
            return;
        }

        await File.WriteAllTextAsync(Locate(WinnerFile), ListLines(winner.Value));
        if (report.Best is Pair best)
        {
            await File.WriteAllTextAsync(Locate(TwoBestFile), ListLines(best.First, best.Second));
        }
        else
        {
            File.Delete(Locate(TwoBestFile));
        }
    }

    private static string ListLines(params Wrapper[] wrappers) =>
        string.Concat(wrappers.Select(wrapper => WrapperNames.NameOf(wrapper) + "\n"));

    private string Locate(string file) => Path.Combine(resultsFolder, file);
}
