using ModelBench.Copies;
using ModelBench.Running;

namespace ModelBench;

public static class SpecReviewCommand
{
    public const string Option = "--spec-review-test";

    public static ReviewTestKind Kind { get; } = new ReviewTestKind(
        Option: Option,
        Case: "spec case",
        HasCases: SpecReviewCases.HasPlanted,
        ListTrialSkills: StartCheckRequest.ListSpecReviewTrialSkills,
        RunAsync: (bench, reviewers) => new SpecReviewTest(bench).RunAsync(reviewers))
    {
        NoneToReview = "No ticket has spec cases, so no spec is reviewed.",
    };
}

public sealed partial class CommandLine
{
    private static bool IsReviewTestCall(IReadOnlyList<string> arguments) =>
        arguments.Contains(ReviewCall.Option) || arguments.Contains(SpecReviewCommand.Option);

    private Task<ExitCode> RunEitherReviewTestAsync(IReadOnlyList<string> arguments, RepositoryFiles files)
    {
        ReviewTestKind kind = arguments.Contains(ReviewCall.Option)
            ? ReviewTestKind.OfChanges
            : SpecReviewCommand.Kind;
        return RunReviewTestAsync(kind, ReviewCall.Read(arguments, kind), files);
    }
}
