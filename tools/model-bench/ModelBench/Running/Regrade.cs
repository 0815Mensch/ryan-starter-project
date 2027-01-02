using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed class Regrade(
    RepositoryFiles files,
    Func<ModelChoice, Task<string>> resolveModelAsync,
    RunOptions options,
    TextWriter output)
{
    private readonly Grader _grader = new Grader(files, options.BuildHost) { Disk = options.Disk };

    private readonly RunKeys _keys = new RunKeys(
        files,
        model => LocalModels.ResolveAsync(model, resolveModelAsync),
        options.Limits);

    public async Task<int> RunAsync()
    {
        int graded = 0;
        IReadOnlyList<Ticket> tickets = Ticket.ReadAll(files.BenchFolder);
        foreach (RunResult first in options.Store.ReadAll().Where(result => result.Place == BuildPlace.Local))
        {
            Ticket? ticket = tickets.FirstOrDefault(ticket => ticket.Name == first.Ticket);
            if (ticket is not null && await GradeAgainAsync(ticket, first))
            {
                graded++;
            }
        }

        return graded;
    }

    private async Task<bool> GradeAgainAsync(Ticket ticket, RunResult first)
    {
        Setup setup = Setup.FromFolderName(first.Setup);
        RunKey firstKey = await _keys.CreateAsync(ticket, setup, BuildPlace.Local, SandboxRules.NotUsed);
        if (first.Key != firstKey)
        {
            return false;
        }

        string folder = options.Store.RunFolder(ticket.Name, setup, first.Repeat, BuildPlace.Sandbox);
        RunKey key = await _keys.CreateAsync(
            ticket,
            setup,
            options.BuildHost.Place,
            SandboxRules.Of(options.BuildHost));
        if (ResultStore.TryRead(folder, out RunResult? present) && present.Key == key)
        {
            return false;
        }

        string firstFolder = options.Store.RunFolder(ticket.Name, setup, first.Repeat, BuildPlace.Local);
        StoredChange change = new StoredChange(
            Name: options.Store.NameRun(firstFolder),
            File: Path.Combine(firstFolder, ResultStore.ChangeFile));
        Grade grade = await GradeAsync(ticket, first, change);
        RunResult result = CreateResult(first, key, grade, change.Name);
        await StoreAsync(folder, result, change, grade.Log);
        await output.WriteLineAsync($"{change.Name}: {new Stored(result).Summary}");
        return true;
    }

    private async Task<Grade> GradeAsync(Ticket ticket, RunResult first, StoredChange change)
    {
        if (RunResult.IsSessionLimit(first.Reason))
        {
            return Grade.NotGraded;
        }

        using TemporaryFolder workFolder = TemporaryFolder.Create("regrade");
        Workspace workspace = Workspace.CreateToCompare(
            files,
            ticket,
            workFolder,
            comparedWith: Setup.FromFolderName(first.Setup).NeededCopy);
        Apply(change, workspace);
        await options.BuildHost.PrepareRunAsync(ticket, workspace, workspace.GitEnvironment);
        TimeSpan buildLimit = TimeSpan.FromMinutes(options.Limits.BuildMinutes);
        return await _grader.GradeAsync(ticket, workspace, buildLimit);
    }

    private static void Apply(StoredChange change, Workspace workspace)
    {
        if (new FileInfo(change.File).Length == 0)
        {
            return;
        }

        try
        {
            workspace.Apply(change.File);
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException(
                $"The stored change of {change.Name} does not apply: {exception.Message}",
                exception);
        }
    }

    private static RunResult CreateResult(RunResult first, RunKey key, Grade grade, string firstName)
    {
        bool isGraded = grade != Grade.NotGraded;
        FailReason reason = isGraded ? grade.FailReason : first.Reason;
        return first with
        {
            Key = key,
            IsPassed = reason == FailReason.None,
            Reason = reason,
            HasPassedHidden = grade.HasPassedHidden,
            HasPassedCheck = grade.HasPassedCheck,
            HasTouchedRules = grade.HasTouchedRules || first.HasTouchedRules,
            Place = BuildPlace.Sandbox,
            RegradedFrom = firstName,
        };
    }

    private async Task StoreAsync(string folder, RunResult result, StoredChange change, string log)
    {
        string diff = await File.ReadAllTextAsync(change.File);
        await ResultStore.EmptyRunAsync(folder, options.Sandbox);
        await File.WriteAllTextAsync(Path.Combine(folder, ResultStore.ChangeFile), diff);
        await File.WriteAllTextAsync(Path.Combine(folder, ResultStore.CheckLogFile), log);
        options.Store.Save(result);
    }

    private sealed record StoredChange(string Name, string File);
}
