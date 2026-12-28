namespace Starter.Tests;

public sealed partial class CheckOpenPrsTests
{
    [Fact]
    public void Assert_a_review_and_a_proof_naming_the_head_commit_are_found()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        _comments.Add(pullNumber: 4, body: MockComments.CreateReview(ReadShortHead(4)), authorAssociation: "MEMBER");
        _comments.Add(pullNumber: 4, body: MockComments.CreateProof(ReadShortHead(4)), authorAssociation: "OWNER");

        ProgramRun run = RunScript();

        Assert.StartsWith($"#4 {ReadShortHead(4)} check:passed review:yes proof:yes\n", run.Output);
    }

    [Fact]
    public void Assert_a_comment_from_someone_else_does_not_count()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        string proof = MockComments.CreateProof(ReadShortHead(4));
        _comments.Add(pullNumber: 4, body: proof, authorAssociation: "CONTRIBUTOR");

        ProgramRun run = RunScript();

        Assert.StartsWith($"#4 {ReadShortHead(4)} check:passed review:no proof:no\n", run.Output);
    }

    [Fact]
    public void Assert_a_comment_naming_another_commit_does_not_count()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        _comments.Add(pullNumber: 4, body: MockComments.CreateProof(UnknownCommit), authorAssociation: "MEMBER");

        ProgramRun run = RunScript();

        Assert.StartsWith($"#4 {ReadShortHead(4)} check:passed review:no proof:no\n", run.Output);
    }

    [Fact]
    public void Assert_a_proof_on_a_later_page_of_comments_counts()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        _comments.FillFirstPage(pullNumber: 4);
        _comments.Add(pullNumber: 4, body: MockComments.CreateProof(ReadShortHead(4)), authorAssociation: "OWNER");

        ProgramRun run = RunScript();

        Assert.StartsWith($"#4 {ReadShortHead(4)} check:passed review:no proof:yes\n", run.Output);
    }

    [Fact]
    public void Assert_a_failing_comment_read_keeps_the_lines_of_the_pull_requests_before_it()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        OpenPullRequest(number: 9, file: "pie.txt", content: "apple\n");
        _comments.RemoveAnswer(pullNumber: 9);

        ProgramRun run = RunScriptOnProcessors(OneProcessor);

        Assert.StartsWith($"#4 {ReadShortHead(4)} check:passed review:no proof:no\n", run.Output);
        Assert.Contains("gh failed: ", run.Output);
        Assert.DoesNotContain("#9", run.Output);
        Assert.Equal(1, run.ExitCode);
    }
}
