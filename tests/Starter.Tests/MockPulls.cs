namespace Starter.Tests;

internal sealed class MockPulls
{
    private readonly List<ListedPull> _listed = [];

    private readonly MockGh _gh;

    private readonly string _repository;

    public MockPulls(MockGh gh, string repository)
    {
        _gh = gh;
        _repository = repository;
    }

    public IEnumerable<ListedPull> All => _listed;

    public ListedPull First => _listed[0];

    public void Add(int number, bool isDraft, string? headRepository, string sha)
    {
        ListedRepository? head = headRepository is null ? null : new ListedRepository(headRepository);
        ListedRepository origin = new ListedRepository(_repository);
        _listed.Add(new ListedPull(
            number,
            isDraft,
            Head: new ListedBranch(head, sha, Ref: $"pull-{number}"),
            Base: new ListedBranch(origin, Sha: "", Ref: "main")));
    }

    public void ChangeBase(int number, string baseBranch)
    {
        int index = _listed.FindIndex(pull => pull.Number == number);
        _listed[index] = _listed[index] with { Base = _listed[index].Base with { Ref = baseBranch } };
    }

    public void Answer(int page, IEnumerable<ListedPull> pulls) =>
        _gh.AnswerWith(MockGh.BuildPagePath($"repos/{_repository}/pulls?state=open&", page), pulls);

    internal sealed record ListedRepository(string FullName);

    internal sealed record ListedBranch(ListedRepository? Repo, string Sha, string Ref);

    internal sealed record ListedPull(int Number, bool Draft, ListedBranch Head, ListedBranch Base);
}
