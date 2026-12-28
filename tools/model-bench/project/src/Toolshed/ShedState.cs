namespace Toolshed;

public record ShedState(IReadOnlyList<Tool> Tools, IReadOnlyList<Member> Members, IReadOnlyList<Loan> Loans);
