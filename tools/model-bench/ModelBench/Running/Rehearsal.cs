using System.Globalization;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class Rehearsal(RehearsalPlan plan, TextWriter output)
{
    private static readonly Dictionary<ReviewMethod, string> MethodNames = new Dictionary<ReviewMethod, string>
    {
        [ReviewMethod.WithoutSkills] = "without skills",
        [ReviewMethod.Handoff] = "with skills, handoff",
        [ReviewMethod.Continuous] = "with skills, continuous worker",
    };

    public async Task ListAsync()
    {
        await DescribeAsync();
        foreach (Setup setup in plan.Setups)
        {
            await output.WriteLineAsync($"  {NameOf(setup)}");
        }
    }

    public async Task<bool> RunAsync(Func<Setup, Task<TicketRunOutcome>> runAsync)
    {
        await DescribeAsync();
        IReadOnlyList<Setup> setups = plan.Setups;
        List<SetupCheck> checks = [];
        foreach ((int index, Setup setup) in setups.Index())
        {
            await output.WriteLineAsync($"{index + 1}/{setups.Count} {NameOf(setup)}");
            SetupCheck check = await CheckAsync(setup, runAsync);
            await output.WriteLineAsync(check is PassedSetup ? "  passed" + check.Note : "  failed" + check.Note);
            checks.Add(check);
        }

        return await SummarizeAsync(checks);
    }

    private static async Task<SetupCheck> CheckAsync(Setup setup, Func<Setup, Task<TicketRunOutcome>> runAsync)
    {
        TicketRunOutcome outcome;
        try
        {
            outcome = await runAsync(setup);
        }
        catch (Exception exception) when (exception is not (DiskFullException or SandboxLeftException))
        {
            outcome = new Stopped(exception.Message);
        }

        return outcome is Stored stored
            ? CheckStoredRun(setup, stored.Result)
            : new FailedSetup(setup, $": {outcome.Summary}");
    }

    private static SetupCheck CheckStoredRun(Setup setup, RunResult result)
    {
        bool hasNoOutput = result.Usage.Sum(usage => usage.Tokens.Output) == 0;
        return result.Reason switch
        {
            FailReason.WrapperError => new FailedSetup(setup, ": the wrapper broke (WrapperError)"),
            FailReason.ModelError =>
                new FailedSetup(setup, ": the model server answered with an error (ModelError)"),
            _ when hasNoOutput => new FailedSetup(setup, $": the model gave no output ({result.Reason})"),
            FailReason.None => new PassedSetup(setup, " (the task was solved)"),
            _ => new PassedSetup(setup, $" (not solved: {result.Reason})"),
        };
    }

    private static string NameOf(Setup setup) =>
        $"{WrapperNames.NameOf(setup.LocalWrapper)}, {MethodNames[setup.Method]}";

    private static string FirstLineOf(string text) => text.ReplaceLineEndings("\n").Split('\n')[0];

    private async Task DescribeAsync()
    {
        Limits limits = plan.Limits;
        Limits withSkills = limits.ForSkills();
        await output.WriteLineAsync(
            $"Rehearsal: {plan.Model} on {plan.Ticket.Name}, {plan.Setups.Count} setups.");
        await output.WriteLineAsync(string.Create(
            CultureInfo.InvariantCulture,
            $"A session: {limits.Turns} turns, {limits.SessionMinutes} minutes. With skills a whole run has "
            + $"{withSkills.Turns} turns, {withSkills.SessionMinutes} minutes. "
            + $"A build: {limits.BuildMinutes} minutes."));
        await output.WriteLineAsync($"Results: {plan.ResultsFolder}");
    }

    private async Task<bool> SummarizeAsync(IReadOnlyList<SetupCheck> checks)
    {
        await output.WriteLineAsync("\nSummary:");
        foreach (SetupCheck check in checks)
        {
            string line = check is PassedSetup
                ? $"  passed  {NameOf(check.Setup)}"
                : $"  failed  {NameOf(check.Setup)}{FirstLineOf(check.Note)}";
            await output.WriteLineAsync(line);
        }

        int passed = checks.OfType<PassedSetup>().Count();
        await output.WriteLineAsync($"{passed} of {checks.Count} setups passed.");
        return passed == checks.Count;
    }

    private abstract record SetupCheck(Setup Setup, string Note);

    private sealed record PassedSetup(Setup Setup, string Note) : SetupCheck(Setup, Note);

    private sealed record FailedSetup(Setup Setup, string Note) : SetupCheck(Setup, Note);
}
