namespace Starter.Tests;

internal sealed class MockComments
{
    private const string ReviewTable = "| Criterion | Result |\n|---|---|\n| Tests pass | yes |\n";

    private readonly Dictionary<int, List<ListedComment>> _byPull = [];

    private readonly MockGh _gh;

    private readonly string _repositoryPath;

    public MockComments(MockGh gh, string repositoryPath)
    {
        _gh = gh;
        _repositoryPath = repositoryPath;
    }

    public static string CreateReview(string commit) => $"Review result for {commit}.\n\n{ReviewTable}";

    public static string CreateProof(string commit) => $"Proof of testing for {commit}: proven.\n";

    public void Add(int pullNumber, string body, string authorAssociation) =>
        AddAll(pullNumber: pullNumber, bodies: [body], authorAssociation: authorAssociation);

    public void AddAll(int pullNumber, IEnumerable<string> bodies, string authorAssociation)
    {
        _byPull.TryAdd(pullNumber, []);
        _byPull[pullNumber].AddRange(bodies.Select(body => new ListedComment(body, authorAssociation)));
    }

    public void FillFirstPage(int pullNumber) =>
        AddAll(
            pullNumber: pullNumber,
            bodies: Enumerable.Repeat("Thanks!", MockGh.PageSize),
            authorAssociation: "MEMBER");

    public void Answer(IEnumerable<int> pullNumbers)
    {
        foreach (int pullNumber in pullNumbers)
        {
            AnswerPages(pullNumber, _byPull.GetValueOrDefault(pullNumber, []));
        }
    }

    private void AnswerPages(int pullNumber, List<ListedComment> comments)
    {
        AnswerPage(pullNumber, page: 1, comments.Take(MockGh.PageSize));
        AnswerPage(pullNumber, page: 2, comments.Skip(MockGh.PageSize));
    }

    private void AnswerPage(int pullNumber, int page, IEnumerable<ListedComment> comments) =>
        _gh.AnswerWith(BuildPagePath(pullNumber, page), comments);

    private string BuildPagePath(int pullNumber, int page) =>
        $"{_repositoryPath}/issues/{pullNumber}/comments?per_page={MockGh.PageSize}&page={page}";

    private sealed record ListedComment(string Body, string AuthorAssociation);
}
