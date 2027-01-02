using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public static class FreshReviewer
{
    public static async Task<ReviewOutcome> AskAsync(RoleSessions sessions, RunRecord record, ReviewerTask task)
    {
        SkillCopy.PointAtOriginFor(task.Setup.ModelOf(Role.Reviewer), task.Copy);
        RoleStart start = new RoleStart(
            task.Ticket,
            Role.Reviewer,
            task.Setup,
            task.Copy,
            CanBuild: !task.Setup.Writer.IsLocal)
        {
            Skills = SkillSet.WithoutSubagents,
            IsOfOneSession = true,
        };
        RoleSession reviewer = await sessions.OpenAsync(start, record);
        SessionOutcome review = await reviewer.AskAsync(task.Prompt);
        return review is Completed { Text: string text }
            ? new Reviewed(Rounds: 1, ReviewVerdicts.FindLast(text))
            : new Ended(Rounds: 0, ReviewVerdict.None, review);
    }

    public static void WriteInCopy(Workspace copy, string path, string text)
    {
        string file = Path.Combine(copy.Root, path);
        Directory.CreateDirectory(Path.Combine(file, ".."));
        File.WriteAllText(file, text);
    }
}

public sealed record ReviewerTask(Ticket Ticket, Setup Setup, Workspace Copy, string Prompt);
