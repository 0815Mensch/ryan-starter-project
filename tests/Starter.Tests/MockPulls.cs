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

    public IEnumerable<int> Numbers => _listed.Select(pull => pull.Number);

    public void Add(int number, bool isDraft, string? headRepository, string sha)
    {
        ListedRepository? head = headRepository is null ? null : new ListedRepository(headRepository);
        ListedRepository origin = new ListedRepository(_repository);
        _listed.Add(new ListedPull(number, isDraft, new ListedBranch(head, sha), new ListedBranch(origin, Sha: "")));
    }

    public void Answer(int page, IEnumerable<ListedPull> pulls) =>
        _gh.AnswerWith($"repos/{_repository}/pulls?state=open&per_page={MockGh.PageSize}&page={page}", pulls);

    internal sealed record ListedRepository(string FullName);

    internal sealed record ListedBranch(ListedRepository? Repo, string Sha);

    internal sealed record ListedPull(int Number, bool Draft, ListedBranch Head, ListedBranch Base);
}
