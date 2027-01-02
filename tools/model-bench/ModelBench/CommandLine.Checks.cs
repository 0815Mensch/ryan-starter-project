using ModelBench.Authoring;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench;

public sealed partial class CommandLine
{
    private static void ThrowIfWithoutSkills(RunCommand command)
    {
        string[] unskilled = [.. command.Setups.Where(setup => !setup.UsesSkills).Select(setup => setup.FolderName)];
        if (command.Task is BenchTask.Runs or BenchTask.SpecTest && unskilled.Length > 0)
        {
            throw new FormatException(
                "A setup without +skills is refused: runs without skills are made only as the fallback of a setup "
                + "that fails nearly everything with skills. Add +skills or +skills-continuous to: "
                + string.Join(", ", unskilled));
        }
    }

    private static IEnumerable<ModelChoice> ListModels(IEnumerable<Setup> setups) =>
        setups.SelectMany(setup => setup.Reviewer is WithReviewer reviewer
            ? [setup.Writer, reviewer.Model]
            : new[] { setup.Writer });

    private Task ThrowIfContextTooSmallAsync(IEnumerable<ModelChoice> models, LocalModels local) =>
        ContextSize.ThrowIfTooSmallAsync(models, model => local.LoadAsync(model, resolveModelAsync));

    private static RunCommand WithTask(RunCommand command, BenchTask task) =>
        command.Task is BenchTask.Runs || command.Task == task
            ? command with { Task = task }
            : throw new FormatException(
                $"--report, {JudgeFlag}, {PackFlag}, {ReferenceFlag}, {ReferenceSpecFlag}, {RegradeFlag}, "
                + $"{SelfTestFlag} and {SpecTestFlag} cannot be used together.");

    private static bool HasRepeatsWithoutTicket(RunCommand command) =>
        command.TicketNames.Count == 0 && command.Repeats != UsualRepeats;

    private static RunCommand CheckSetups(RunCommand command)
    {
        string refusal = (command.Task, command.Setups.Count) switch
        {
            (BenchTask.Runs or BenchTask.SpecTest, 0) => "Name at least one setup.",
            (BenchTask.Runs, _) when HasRepeatsWithoutTicket(command) =>
                $"--repeats needs --ticket: the tiers are climbed with {UsualRepeats} runs of each ticket.",
            (BenchTask.SelfTest, > 0) => $"{SelfTestFlag} takes no setup.",
            (BenchTask.Report, > 0) => "--report takes no setup: it reads the stored results.",
            (BenchTask.Pack, > 0) => $"{PackFlag} takes no setup: it zips the stored results.",
            (BenchTask.Pack, _) when command.TicketNames.Count > 0 =>
                $"{PackFlag} takes no --ticket: it zips every stored result.",
            (BenchTask.Regrade, > 0) => $"{RegradeFlag} takes no setup: it grades the stored results.",
            (BenchTask.Regrade, _) when command.Builds != BuildPlace.Sandbox =>
                $"{RegradeFlag} grades in the sandbox: leave --builds out.",
            (BenchTask.Regrade, _) when command.TicketNames.Count > 0 =>
                $"{RegradeFlag} takes no --ticket: it grades every current local result.",
            (BenchTask.Reference, > 0) => $"{ReferenceFlag} takes no setup: its sessions are fixed.",
            (BenchTask.Reference, _) => Reference.SolvingSetup.RefuseUnbuilt(),
            (BenchTask.ReferenceSpec, > 0) => $"{ReferenceSpecFlag} takes no setup: its sessions are fixed.",
            (BenchTask.ReferenceSpec, _) => Reference.SolvingSetup.RefuseUnbuilt(),
            (BenchTask.Judge, > 0) => $"{JudgeFlag} takes no setup: it scores the stored results.",
            (BenchTask.Judge, _) when command.TicketNames.Count > 0 =>
                $"{JudgeFlag} takes no --ticket: it scores every current passing change.",
            _ => "",
        };
        return refusal.Length == 0 ? command : throw new FormatException(refusal);
    }
}
