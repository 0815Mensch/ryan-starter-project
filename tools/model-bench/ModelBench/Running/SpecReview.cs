using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class SpecReview(RepositoryFiles files, RoleSessions sessions)
{
    private const string LeftOutNote = "The spec leaves out Design, Slices and Plan on purpose.";

    public static string WritePrompt(string ticketName)
    {
        string handoff = HandoffPrompts.WriteReview(
            new ReviewAsked(ReviewKind.Spec, Spec: LocateSpec(ticketName), Range: ""),
            new ReviewerExtras(PushOutput: "", Findings: ""));
        string ticketLine = $"The spec was written from the ticket in {LocateTicket(ticketName)}.";
        return string.Join("\n\n", handoff, ticketLine, LeftOutNote);
    }

    public static RunKey CreateKey(RunKey setupKey, ReviewCase reviewCase) =>
        RunKey.ForPrompt(RunKey.ForCase(setupKey, reviewCase), WritePrompt(ticketName: "<KEY>"));

    public async Task<ReviewOutcome> RunAsync(Ticket ticket, ReviewCase reviewCase, Setup setup, RunRecord record)
    {
        Workspace copy = Workspace.Create(files, ticket, record.CreateFolder("review"), setup.NeededCopy);
        CommitCase(copy, ticket, reviewCase);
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

    private static string LocateTicket(string ticketName) => $"specs/{ticketName}/ticket.md";

    private static string LocateSpec(string ticketName) => $"specs/{ticketName}/spec.md";

    private static void CommitCase(Workspace copy, Ticket ticket, ReviewCase reviewCase)
    {
        string spec = Path.Combine(copy.Root, LocateSpec(ticket.Name));
        Directory.CreateDirectory(Path.Combine(spec, ".."));
        File.WriteAllText(Path.Combine(copy.Root, LocateTicket(ticket.Name)), ticket.Text.ReplaceLineEndings("\n"));
        File.WriteAllText(spec, ticket.SpecText);
        reviewCase.ApplyTo(copy);

        // One message for every case, so that the history does not tell them apart.
        SkillCopy.Commit(copy, message: "The spec to review");

        // The project's check runs in the hook, and a spec review has no check.
        Git.Run(copy.Root, copy.GitEnvironment, "push", "--quiet", "--no-verify", "origin", "HEAD");
    }
}
