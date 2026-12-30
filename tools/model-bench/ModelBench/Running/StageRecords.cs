using ModelBench.Judging;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;

namespace ModelBench.Running;

public sealed class StageRecords(string resultsFolder)
{
    public const string WinnerFile = "winner.txt";

    public const string SkillsWinnerFile = "winner-skills.txt";

    public const string TwoBestFile = "two-best.txt";

    public Winners ReadWinners() => new Winners(
        WithoutSkills: ReadWinner(WinnerFile, Winners.NoneRecorded.WithoutSkills),
        WithSkills: ReadWinner(SkillsWinnerFile, Winners.NoneRecorded.WithSkills));

    public TwoBest ReadTwoBest()
    {
        string file = Locate(TwoBestFile);
        Wrapper[] named = File.Exists(file)
            ? [.. File.ReadAllLines(file).Select(line => ParseRecorded(file, line.Trim())).Distinct()]
            : [];
        return named is [Wrapper first, Wrapper second]
            ? new Pair(First: first, Second: second)
            : new NoPair(
                $"The second stage needs two best wrappers in {TwoBestFile} of the results folder. "
                + "The first stage (--wrappers) records them.");
    }

    private static Wrapper ParseRecorded(string file, string name)
    {
        try
        {
            return WrapperNames.Parse(name);
        }
        catch (FormatException exception)
        {
            throw new FormatException(
                $"The recorded wrapper in \"{file}\" is damaged: {exception.Message}\n" +
                "Correct the file, or run the first stage (--wrappers) again to record them.");
        }
    }

    public Setup[] CompleteSetups(
        IReadOnlyList<Setup> setups,
        BuildPlace place,
        SkillsLaunches skillsLaunches)
    {
        Winners recorded = setups.Any(setup => setup.Wrapper is NotNamed && setup.HasLocalRole)
            ? ReadWinners()
            : Winners.NoneRecorded;
        Setup[] complete = [.. setups.Select(setup => setup.Resolve(recorded)).Distinct()];
        string? refusal = complete
            .SelectMany(setup => new[]
            {
                setup.RefuseUnbuilt(skillsLaunches),
                setup.RefuseSecondReviewer(),
                setup.RefusePlace(place),
            })
            .FirstOrDefault(refusal => refusal.Length > 0);
        return refusal is null ? complete : throw new FormatException(refusal);
    }

    public async Task SaveAsync(StageReportResult report)
    {
        await SaveReportAsync(StageReport.FileName, report);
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

    public async Task SaveWithSkillsAsync(StageReportResult report)
    {
        await SaveReportAsync(StageReport.SkillsFileName, report);
        if (report.Winner is Chosen winner)
        {
            await File.WriteAllTextAsync(Locate(SkillsWinnerFile), ListLines(winner.Value));
        }
    }

    private static string ListLines(params Wrapper[] wrappers) =>
        string.Concat(wrappers.Select(wrapper => WrapperNames.NameOf(wrapper) + "\n"));

    private Wrapper ReadWinner(string name, Wrapper unrecorded)
    {
        string file = Locate(name);
        if (!File.Exists(file))
        {
            return unrecorded;
        }

        try
        {
            return WrapperNames.Parse(File.ReadAllText(file).Trim());
        }
        catch (FormatException exception)
        {
            throw new FormatException(
                $"The recorded winner in \"{file}\" is damaged: {exception.Message}\n" +
                "Delete the file to go back to Claude Code.");
        }
    }

    private async Task SaveReportAsync(string name, StageReportResult report)
    {
        Directory.CreateDirectory(resultsFolder);
        await File.WriteAllTextAsync(Locate(name), report.Markdown);
    }

    private string Locate(string file) => Path.Combine(resultsFolder, file);
}
