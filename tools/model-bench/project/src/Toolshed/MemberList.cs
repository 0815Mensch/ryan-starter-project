using System.Diagnostics.CodeAnalysis;

namespace Toolshed;

public class MemberList
{
    private readonly OrderedDictionary<string, Member> _members = [];

    public IReadOnlyList<Member> All => [.. _members.Values];

    public void Add(Member member) => _members.Add(member.Id, member);

    public bool TryFind(string id, [MaybeNullWhen(false)] out Member member) => _members.TryGetValue(id, out member);
}
