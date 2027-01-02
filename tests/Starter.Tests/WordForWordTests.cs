namespace Starter.Tests;

public sealed class WordForWordTests : IDisposable
{
    private const string LimitFile = "src/Limit.cs";

    private static readonly string[] LimitFix = [$"--- {LimitFile}", "-int limit = 3;", "+int limit = 5;"];

    private readonly ReviewedRepository _repository = ReviewedRepository.Create();

    public static TheoryData<string> OtherContents =>
    [
        "int Fee(int amount)\n{\n    return amount * 4;\n}\n",
        "int Fee(int amount)\n{\n    return amount * 3;\n    Log();\n}\n",
        "int Fee(int amount)\n{\n}\n",
        "int Fee(int amount)\n{\nreturn amount * 3;\n}\n",
        "int Fee(int amount)\n{\n    return amount * 3;\n}",
    ];

    public static TheoryData<string> ReviewsInDoubt =>
    [
        "Findings:\n- Critical: src/Fee.cs:3: write `    return amount * 3;`\n\nVerdict: Not clean\n",
        ReviewedRepository.Review(Fix(), "- Important: src/Fee.cs:1: no test"),
        ReviewedRepository.Review(Fix(), "and also rename the method"),
        ReviewedRepository.Review(Fix()).Replace("Findings:", "Notes:", StringComparison.Ordinal),
        ReviewedRepository.Review(Fix()).Replace("Verdict:", "Result:", StringComparison.Ordinal),
        ReviewedRepository.Review(Fix()) + ReviewedRepository.Review("- Critical: src/Fee.cs:1: no guard"),
        ReviewedRepository.Review(Fix()).Replace("\n```\n", "\n", StringComparison.Ordinal),
        ReviewedRepository.Review(
            Fix(),
            ReviewedRepository.Finding("Important", $"--- {ReviewedRepository.FeeFile}", " {")),
        ReviewedRepository.Review(Fix(), ReviewedRepository.Finding("Minor", "@@", "+Log();")),
        ReviewedRepository.Review($"```diff\n{string.Join('\n', ReviewedRepository.FeeFix)}\n```"),
    ];

    public static TheoryData<string[]> BlocksWithoutOnePlace =>
    [
        new[] { $"--- {ReviewedRepository.FeeFile}", "+// fee" },
        new[] { $"--- {ReviewedRepository.FeeFile}", "-return amount * 2;", "+return amount * 3;" },
        new[] { $"--- {ReviewedRepository.FeeFile}", " ", "+// fee" },
        new[] { $"--- {ReviewedRepository.FeeFile}", "-    return amount", "+    return total" },
    ];

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void Assert_a_fix_that_is_the_block_is_word_for_word()
    {
        FixFee(ReviewedRepository.FeeAsFixed);

        Assert.IsType<FixVerdict.Confirmed>(Check(ReviewedRepository.Review(Fix())));
    }

    [Fact]
    public void Assert_the_blocks_of_two_reviews_in_two_files_are_word_for_word()
    {
        _repository.Write(LimitFile, "int limit = 3;\n");
        _repository.Commit();
        _repository.Write(LimitFile, "int limit = 5;\n");
        _repository.Write(
            ReviewedRepository.FeeFile,
            "// The fee\n" + ReviewedRepository.FeeAsFixed);
        _repository.Commit();

        FixVerdict verdict = Check(
            ReviewedRepository.Review(
                Fix(),
                ReviewedRepository.Finding(
                    "Minor",
                    $"--- {ReviewedRepository.FeeFile}",
                    "+// The fee",
                    " int Fee(int amount)")),
            ReviewedRepository.Review(ReviewedRepository.Finding("**Important**", LimitFix)),
            "**Findings:** none\n\n**Verdict:** Clean\n");

        Assert.IsType<FixVerdict.Confirmed>(verdict);
    }

    [Fact]
    public void Assert_an_indented_block_fixes_a_file_with_windows_line_ends()
    {
        _repository.Write(ReviewedRepository.FeeFile, InWindowsLines(ReviewedRepository.FeeAsReviewed));
        _repository.Commit();
        FixFee(InWindowsLines(ReviewedRepository.FeeAsFixed));

        string review = ReviewedRepository.Review(Fix().Replace("\n", "\n  ", StringComparison.Ordinal));

        Assert.IsType<FixVerdict.Confirmed>(Check(review));
    }

    [Theory]
    [MemberData(nameof(OtherContents))]
    public void Assert_a_changed_an_extra_or_a_missing_line_is_not_word_for_word(string content)
    {
        FixFee(content);

        Assert.IsType<FixVerdict.Refused>(Check(ReviewedRepository.Review(Fix())));
    }

    [Theory]
    [MemberData(nameof(ReviewsInDoubt))]
    public void Assert_a_review_in_doubt_confirms_nothing(string review)
    {
        FixFee(ReviewedRepository.FeeAsFixed);

        Assert.IsType<FixVerdict.Refused>(Check(review));
    }

    [Theory]
    [MemberData(nameof(BlocksWithoutOnePlace))]
    public void Assert_a_block_whose_old_lines_are_not_in_the_file_is_not_applied(string[] block)
    {
        FixFee("// fee\n" + ReviewedRepository.FeeAsReviewed);

        FixVerdict.Refused verdict = Assert.IsType<FixVerdict.Refused>(
            Check(ReviewedRepository.Review(ReviewedRepository.Finding("Important", block))));

        Assert.Contains("diff block", verdict.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_block_whose_old_lines_are_twice_in_the_file_is_refused()
    {
        _repository.Write(LimitFile, "int limit = 3;\nint limit = 3;\n");
        _repository.Commit();
        _repository.Write(LimitFile, "int limit = 5;\nint limit = 3;\n");
        _repository.Commit();

        Assert.IsType<FixVerdict.Refused>(
            Check(ReviewedRepository.Review(ReviewedRepository.Finding("Important", LimitFix))));
    }

    [Fact]
    public void Assert_overlapping_blocks_are_refused()
    {
        FixFee(ReviewedRepository.FeeAsFixed);

        Assert.IsType<FixVerdict.Refused>(Check(ReviewedRepository.Review(Fix(), Fix())));
    }

    [Fact]
    public void Assert_a_block_left_out_is_not_word_for_word()
    {
        _repository.Write(LimitFile, "int limit = 3;\n");
        _repository.Commit();
        FixFee(ReviewedRepository.FeeAsFixed);

        string review = ReviewedRepository.Review(Fix(), ReviewedRepository.Finding("Important", LimitFix));

        Assert.IsType<FixVerdict.Refused>(Check(review));
    }

    [Theory]
    [InlineData(LimitFile)]
    [InlineData("src/Fee.cs.bak")]
    public void Assert_a_new_file_is_not_word_for_word(string path)
    {
        _repository.Write(path, "int limit = 5;\n");
        FixFee(ReviewedRepository.FeeAsFixed);

        Assert.IsType<FixVerdict.Refused>(Check(ReviewedRepository.Review(Fix())));
    }

    [Fact]
    public void Assert_a_deleted_file_is_not_word_for_word()
    {
        _repository.Write(LimitFile, "int limit = 3;\n");
        _repository.Commit();
        File.Delete(Path.Combine(_repository.Folder, LimitFile));
        FixFee(ReviewedRepository.FeeAsFixed);

        Assert.IsType<FixVerdict.Refused>(Check(ReviewedRepository.Review(Fix())));
    }

    [Fact]
    public void Assert_a_renamed_file_is_not_word_for_word()
    {
        _repository.Write(LimitFile, "int limit = 3;\n");
        _repository.Commit();
        File.Move(Path.Combine(_repository.Folder, LimitFile), Path.Combine(_repository.Folder, "src/Cap.cs"));
        FixFee(ReviewedRepository.FeeAsFixed);

        Assert.IsType<FixVerdict.Refused>(Check(ReviewedRepository.Review(Fix())));
    }

    [Fact]
    public void Assert_a_change_of_a_file_no_block_names_is_not_word_for_word()
    {
        _repository.Write(LimitFile, "int limit = 3;\n");
        _repository.Commit();
        _repository.Write(LimitFile, "int limit = 5;\n");
        FixFee(ReviewedRepository.FeeAsFixed);

        Assert.IsType<FixVerdict.Refused>(Check(ReviewedRepository.Review(Fix())));
    }

    [Fact]
    public void Assert_a_changed_file_mode_is_not_word_for_word()
    {
        _repository.Write(ReviewedRepository.FeeFile, ReviewedRepository.FeeAsFixed);
        GitProgram.Succeed(_repository.Folder, "add", "--all");
        GitProgram.Succeed(_repository.Folder, "update-index", "--chmod=+x", ReviewedRepository.FeeFile);
        GitProgram.Succeed(_repository.Folder, "config", "core.filemode", "false");
        _repository.Commit();

        Assert.IsType<FixVerdict.Refused>(Check(ReviewedRepository.Review(Fix())));
    }

    [Fact]
    public void Assert_no_change_is_not_word_for_word()
    {
        _repository.Commit();

        Assert.IsType<FixVerdict.Refused>(Check("Findings: none\n\nVerdict: Clean\n"));
    }

    [Fact]
    public void Assert_a_commit_that_does_not_exist_confirms_nothing()
    {
        FixVerdict verdict = WordForWord.Check(Git, from: "missing", to: "HEAD", [ReviewedRepository.Review(Fix())]);

        Assert.IsType<FixVerdict.Refused>(verdict);
    }

    private static string Fix() => ReviewedRepository.Finding("Critical", ReviewedRepository.FeeFix);

    private static string InWindowsLines(string content) => content.Replace("\n", "\r\n", StringComparison.Ordinal);

    private void FixFee(string content)
    {
        _repository.Write(ReviewedRepository.FeeFile, content);
        _repository.Commit();
    }

    private FixVerdict Check(params string[] reviews) =>
        WordForWord.Check(Git, from: "HEAD~1", to: "HEAD", reviews);

    private string Git(string input, params string[] arguments)
    {
        ProgramRun run = GitProgram.Run(_repository.Folder, input, arguments);
        return run.ExitCode == 0 ? run.Output : throw new InvalidOperationException(run.Errors);
    }
}
