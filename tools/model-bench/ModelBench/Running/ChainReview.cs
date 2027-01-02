using ModelBench.Copies;
using ModelBench.Grading;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class ChainReview(RepositoryFiles files, RoleSessions sessions, RunOptions options)
{
    private const string CheckFile = "check.txt";

    private const string CaseCommit = "HEAD~1..HEAD";

    private readonly Grader _grader = new Grader(files, options.BuildHost) { Disk = options.Disk };

    public static string WritePrompt(string ticketName) => HandoffPrompts.WriteReview(
        new ReviewAsked(ReviewKind.Combined, Spec: Ticket.LocateSpecInCopy(ticketName), Range: CaseCommit),
        new ReviewerExtras(PushOutput: $"../tmp/{CheckFile}", Findings: "") { Approval = WriterBrief.SpecApproved });

    public async Task<ReviewOutcome> RunAsync(Ticket ticket, ReviewCase reviewCase, Setup setup, RunRecord record)
    {
        Workspace copy = Workspace.Create(files, ticket, record.CreateFolder("review"), setup.NeededCopy);
        CommitCase(copy, ticket, reviewCase);
        await WriteCheckAsync(ticket, copy);
        ReviewerTask task = new ReviewerTask(ticket, setup, copy, WritePrompt(ticket.Name));
        return await FreshReviewer.AskAsync(sessions, record, task);
    }

    private static void CommitCase(Workspace copy, Ticket ticket, ReviewCase reviewCase)
    {
        FreshReviewer.WriteInCopy(copy, Ticket.LocateSpecInCopy(ticket.Name), ticket.SpecText);
        SkillCopy.Commit(copy, message: "The approved spec");
        reviewCase.ApplyTo(copy);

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
