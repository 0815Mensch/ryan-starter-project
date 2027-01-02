using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Sessions.Wrappers.Skills;

namespace ModelBench.Running;

public sealed class StageRecords(string resultsFolder)
{
    public const string WinnerFile = "winner-skills.txt";

    public Setup[] CompleteSetups(
        IReadOnlyList<Setup> setups,
        BuildPlace place,
        SkillsLaunches skillsLaunches)
    {
        Wrapper recorded = setups.Any(setup => setup.Wrapper is NotNamed && setup.HasLocalRole)
            ? ReadWinner()
            : Wrapper.ClaudeCode;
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

    public async Task SaveReportAsync(string name, string markdown)
    {
        Directory.CreateDirectory(resultsFolder);
        await File.WriteAllTextAsync(Locate(name), Printable.Clean(markdown));
    }

    public async Task SaveWinnerAsync(Wrapper winner)
    {
        Directory.CreateDirectory(resultsFolder);
        await File.WriteAllTextAsync(Locate(WinnerFile), WrapperNames.NameOf(winner) + "\n");
    }

    public Wrapper ReadWinner()
    {
        string file = Locate(WinnerFile);
        if (!File.Exists(file))
        {
            return Wrapper.ClaudeCode;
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

    private string Locate(string file) => Path.Combine(resultsFolder, file);
}
