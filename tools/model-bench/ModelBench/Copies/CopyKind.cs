using ModelBench.Running;

namespace ModelBench.Copies;

public enum CopyKind
{
    WithoutSkills,
    WithSkills,
    WithSkillsToRead,
    WithSkillsToCompare,
}

public enum StartSpec
{
    None,
    Approved,
    Ticket,
}

public sealed record StartFile(string Source, string Name);

public static class StartTicketFiles
{
    public static StartFile[] Of(StartSpec spec, Ticket ticket)
    {
        if (spec == StartSpec.Approved)
        {
            Ticket.ThrowIfSpecMissing([ticket]);
            return [new StartFile(ticket.SpecFile, Ticket.LocateSpecInCopy(ticket.Name))];
        }

        return spec == StartSpec.Ticket
            ? [new StartFile(Path.Combine(ticket.Folder, "ticket.md"), WriterBrief.NameTicketFile(ticket))]
            : [];
    }
}
