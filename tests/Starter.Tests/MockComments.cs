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

    public void Add(int pullNumber, string body, string authorAssociation)
    {
        _byPull.TryAdd(pullNumber, []);
        _byPull[pullNumber].Add(new ListedComment(body, authorAssociation));
    }

    public void Answer(IEnumerable<int> pullNumbers)
    {
        foreach (int pullNumber in pullNumbers)
        {
            AnswerPages(pullNumber, _byPull.GetValueOrDefault(pullNumber, []));
        }
    }

    private void AnswerPages(int pullNumber, List<ListedComment> comments)
    {
        ListedComment[][] pages = comments.Chunk(MockGh.PageSize).Append(Array.Empty<ListedComment>()).ToArray();
        for (int index = 0; index < pages.Length; index++)
        {
            _gh.AnswerWith(
                $"{_repositoryPath}/issues/{pullNumber}/comments?per_page={MockGh.PageSize}&page={index + 1}",
                pages[index]);
        }
    }

    private sealed record ListedComment(string Body, string AuthorAssociation);
}
