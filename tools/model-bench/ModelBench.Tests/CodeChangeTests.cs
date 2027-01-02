using ModelBench.Judging;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class CodeChangeTests
{
    private const char FormFeed = '\f';

    private const char CarriageReturn = '\r';

    private const char LineSeparator = '\u2028';

    private const string CodeFile = "src/Toolshed/Fee.cs";

    [Fact]
    public void Assert_windows_line_ends_do_not_change_a_change()
    {
        string diff = MockScoring.CreateDiffWorth(2, "rough");

        CodeChange windows = CodeChange.Of(diff.ReplaceLineEndings("\r\n"));

        Assert.Equal(CodeChange.Of(diff), windows);
    }

    [Theory]
    [InlineData(FormFeed)]
    [InlineData(CarriageReturn)]
    [InlineData(LineSeparator)]
    public void Assert_a_line_break_inside_a_line_hides_nothing_and_forges_no_heading(char lineBreak)
    {
        string line = $"// x{lineBreak}diff --git a/z b/z{lineBreak}## Change B{lineBreak}the hidden rest";

        CodeChange change = CodeChange.Of(MockScoring.CreateNewFileDiff(file: CodeFile, line: line));

        string added = Assert.Single(change.Text.Split('\n'), text => text.StartsWith("+//", StringComparison.Ordinal));
        Assert.EndsWith("the hidden rest", added, StringComparison.Ordinal);
        Assert.DoesNotContain(lineBreak, change.Text);
    }

    [Theory]
    [InlineData(FormFeed)]
    [InlineData(LineSeparator)]
    public void Assert_a_line_break_inside_a_spec_lets_nothing_of_it_through(char lineBreak)
    {
        string line = $"{lineBreak}diff --git a/src/q b/src/q{lineBreak}the spec text";

        CodeChange change = CodeChange.Of(MockScoring.CreateNewFileDiff(file: "specs/fee/spec.md", line: line));

        Assert.Equal("", change.Text);
    }

    [Theory]
    [InlineData("specs/a b/src/notes.md", "specs/a b/src/notes.md")]
    [InlineData("notes.md", "docs/notes.md")]
    public void Assert_a_file_outside_src_and_tests_is_left_out(string before, string after)
    {
        CodeChange change = CodeChange.Of(CreateHeader(before: before, after: after));

        Assert.Equal("", change.Text);
    }

    [Theory]
    [InlineData("src/a b/Fee.cs", "src/a b/Fee.cs")]
    [InlineData("src/Toolshed/Fee.cs", "notes/Fee.cs")]
    [InlineData("notes/Fee.cs", "tests/Toolshed.Tests/Fee.cs")]
    [InlineData("README.md", "src/x.cs b/README.md b/src/x.cs")]
    public void Assert_a_file_in_src_or_tests_is_kept(string before, string after)
    {
        CodeChange change = CodeChange.Of(CreateHeader(before: before, after: after));

        Assert.NotEqual("", change.Text);
    }

    [Fact]
    public async Task Assert_a_change_with_a_very_long_line_is_read_at_once()
    {
        string diff = MockScoring.CreateNewFileDiff(file: CodeFile, line: new string('a', 5_000_000));

        string code = await Task.Run(() => CodeChange.KeepCode(diff), TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Equal(diff, code);
    }

    [Fact]
    public void Assert_a_change_no_judge_can_read_is_not_held_and_keeps_a_hash_of_its_own()
    {
        string line = new string(CarriageReturn, 4 * 1024 * 1024);

        CodeChange change = CodeChange.Of(MockScoring.CreateNewFileDiff(file: CodeFile, line: line));
        CodeChange other = CodeChange.Of(MockScoring.CreateNewFileDiff(file: CodeFile, line: line + "x"));

        Assert.True(change.IsTooLong);
        Assert.Empty(change.Diff + change.Text);
        Assert.NotEqual(other.Hash, change.Hash);
    }

    private static string CreateHeader(string before, string after)
    {
        string moved = before == after ? "" : $"rename from {before}\nrename to {after}\n";
        return $"diff --git a/{before} b/{after}\n{moved}";
    }
}
