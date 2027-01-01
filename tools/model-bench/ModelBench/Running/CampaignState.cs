using ModelBench.Copies;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed record CampaignState(
    string Commit,
    bool IsChanged,
    IReadOnlyDictionary<string, string> TicketHashes,
    IReadOnlyDictionary<string, IReadOnlyList<Wrapper>> SkillsHashes)
{
    public IReadOnlyDictionary<string, string> SpecTicketHashes { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    public static CampaignState Read(RepositoryFiles files, IReadOnlyDictionary<string, string> ticketHashes)
    {
        using TemporaryFolder settings = TemporaryFolder.Create("campaign");
        IReadOnlyDictionary<string, string> environment = Git.CreateBenchEnvironment(settings);
        return new CampaignState(
            Commit: Git.Run(files.Root, environment, "rev-parse", "HEAD").Trim(),
            IsChanged: Git.Run(files.Root, environment, "status", "--porcelain").Length > 0,
            TicketHashes: ticketHashes,
            SkillsHashes: new Dictionary<string, IReadOnlyList<Wrapper>>(StringComparer.Ordinal)
            {
                [RunKey.HashSkills(files)] = Enum.GetValues<Wrapper>(),
            });
    }

    public static Dictionary<string, string> HashTickets(RepositoryFiles files, IReadOnlyList<Ticket> tickets) =>
        tickets.ToDictionary(ticket => ticket.Name, ticket => RunKey.HashTicket(files, ticket), StringComparer.Ordinal);

    public string Describe()
    {
        string note = IsChanged ? " The worktree has changes, which this commit does not hold." : "";
        string[] lines =
        [
            "",
            "## Runner and inputs",
            "",
            $"Runner commit: {Commit}{note}",
            "",
            "Ticket key hashes:",
            "",
            .. ListHashes(TicketHashes),
            "",
            .. DescribeSpecTicketHashes(),
            "Skills hashes of the copy:",
            "",
            .. SkillsHashes.Select(set => $"- {set.Key}: {string.Join(", ", set.Value.Select(WrapperNames.NameOf))}"),
        ];
        return string.Join('\n', lines) + "\n";
    }

    private static IEnumerable<string> ListHashes(IReadOnlyDictionary<string, string> hashes) =>
        hashes.OrderBy(ticket => ticket.Key, StringComparer.Ordinal)
            .Select(ticket => $"- {ticket.Key}: {ticket.Value}");

    private string[] DescribeSpecTicketHashes() =>
        SpecTicketHashes.Count == 0
            ? []
            : ["Ticket key hashes of the spec test:", "", .. ListHashes(SpecTicketHashes), ""];
}
