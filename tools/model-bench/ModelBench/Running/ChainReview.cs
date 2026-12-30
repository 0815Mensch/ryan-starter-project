using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class ChainReview(RepositoryFiles files, RoleSessions sessions, RunOptions options)
{
    private const string CheckFile = "check.txt";

    private const string CaseCommit = "HEAD~1..HEAD";

    private readonly Grader _grader = new Grader(files, options.BuildHost);

    public static string WritePrompt(string ticketName) => HandoffPrompts.WriteReview(
        new ReviewAsked(ReviewKind.Combined, Spec: LocateSpec(ticketName), Range: CaseCommit),
        new ReviewerExtras(PushOutput: $"../tmp/{CheckFile}", Findings: ""));

    public async Task<ReviewOutcome> RunAsync(Ticket ticket, ReviewCase reviewCase, Setup setup, RunRecord record)
    {
        Workspace copy = Workspace.Create(files, ticket, record.CreateFolder("review"), setup.NeededCopy);
        CommitCase(copy, ticket, reviewCase);
        await WriteCheckAsync(ticket, copy);
        SkillCopy.PointAtOriginFor(setup.ModelOf(Role.Reviewer), copy);
        RoleStart start = new RoleStart(
            ticket,
            Role.Reviewer,
            setup,
            copy,
            CanBuild: !setup.Writer.IsLocal);
        RoleSession reviewer = await sessions.OpenAsync(start, record);
        SessionOutcome review = await reviewer.AskAsync(WritePrompt(ticket.Name));
        return review is Completed { Text: string text }
            ? new Reviewed(Rounds: 1, ReviewVerdicts.Read(text))
            : new Ended(Rounds: 0, ReviewVerdict.None, review);
    }

    private static string LocateSpec(string ticketName) => $"specs/{ticketName}/spec.md";

    private static void CommitCase(Workspace copy, Ticket ticket, ReviewCase reviewCase)
    {
        string spec = Path.Combine(copy.Root, LocateSpec(ticket.Name));
        Directory.CreateDirectory(Path.Combine(spec, ".."));
        File.WriteAllText(spec, ticket.Text.ReplaceLineEndings("\n"));
        SkillCopy.Commit(copy, message: "The ticket as the spec");
        foreach (string diff in reviewCase.Diffs)
        {
            copy.Apply(diff);
        }

        SkillCopy.Commit(copy, message: "The change to review");
        FillOrigin(copy);
    }

    private static void FillOrigin(Workspace copy)
    {
        Git.Run(
            copy.WorkFolder,
            copy.GitEnvironment,
            $"--git-dir={copy.OriginFolder}",
            "fetch",
            "--quiet",
            copy.Root,
            "+refs/heads/*:refs/heads/*");
        Git.Run(copy.Root, copy.GitEnvironment, "fetch", "--quiet", "origin");
    }

    private async Task WriteCheckAsync(Ticket ticket, Workspace copy)
    {
        TimeSpan buildLimit = TimeSpan.FromMinutes(options.Limits.BuildMinutes);
        CheckGrade check = await _grader.CheckAsync(ticket, copy, buildLimit);
        await File.WriteAllTextAsync(
            Path.Combine(copy.TempFolder, CheckFile),
            HandoffPrompts.WriteCheckResult(check));
    }
}
