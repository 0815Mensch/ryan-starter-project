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
        _byPull[pullNumber].AddRange(
            bodies.Select(body => new ListedComment(Body: body, AuthorAssociation: authorAssociation)));
        Answer(pullNumber);
    }

    public void FillFirstPage(int pullNumber) =>
        AddAll(
            pullNumber: pullNumber,
            bodies: Enumerable.Repeat("Thanks!", MockGh.PageSize),
            authorAssociation: "MEMBER");

    public void Answer(int pullNumber)
    {
        List<ListedComment> comments = _byPull.GetValueOrDefault(pullNumber, []);
        AnswerPage(pullNumber: pullNumber, page: 1, comments.Take(MockGh.PageSize));
        AnswerPage(pullNumber: pullNumber, page: 2, comments.Skip(MockGh.PageSize));
    }

    public void RemoveAnswer(int pullNumber) => _gh.RemoveAnswer(BuildPagePath(pullNumber: pullNumber, page: 1));

    public string BuildPagePath(int pullNumber, int page) =>
        MockGh.BuildPagePath($"{_repositoryPath}/issues/{pullNumber}/comments?", page);

    private void AnswerPage(int pullNumber, int page, IEnumerable<ListedComment> comments) =>
        _gh.AnswerWith(BuildPagePath(pullNumber: pullNumber, page: page), comments);

    private sealed record ListedComment(string Body, string AuthorAssociation);
}
