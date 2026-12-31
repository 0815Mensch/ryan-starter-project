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

public static class StartTicketFiles
{
    public static (string Source, string Name)[] Of(StartSpec spec, Ticket ticket)
    {
        if (spec == StartSpec.Approved)
        {
            Ticket.ThrowIfSpecMissing([ticket]);
            return [(ticket.SpecFile, WriterBrief.NameSpecFile(ticket))];
        }

        return spec == StartSpec.Ticket
            ? [(Path.Combine(ticket.Folder, "ticket.md"), WriterBrief.NameTicketFile(ticket))]
            : [];
    }
}
