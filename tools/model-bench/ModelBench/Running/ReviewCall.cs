using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed record ReviewCall(IReadOnlyList<ModelChoice> Reviewers, IReadOnlyList<string> Options)
{
    public const string Option = "--review-test";

    private static readonly string[] OtherOptions = [.. SharedOptions.All, ValueOptions.Ticket, ValueOptions.Repeats];

    public static ReviewCall Read(IReadOnlyList<string> arguments, ReviewTestKind kind)
    {
        List<ModelChoice> reviewers = [];
        List<string> options = [];
        Queue<string> left = new Queue<string>(arguments);
        while (left.TryDequeue(out string? name))
        {
            if (name != kind.Option && !OtherOptions.Contains(name))
            {
                throw new FormatException(
                    $"{kind.Option} takes no {name}: "
                    + $"it reviews every {kind.Case} of every ticket, or of those named with {ValueOptions.Ticket}, "
                    + "with each model named.");
            }

            string value = ReadValue(name, left);
            if (name == kind.Option)
            {
                reviewers.AddRange(value.Split(',').Select(ModelChoice.Parse));
            }
            else
            {
                options.AddRange([name, value]);
            }
        }

        return new ReviewCall([.. reviewers.Distinct()], options);
    }

    public static string ReadValue(string name, Queue<string> left) =>
        left.TryDequeue(out string? value) ? value : throw new FormatException($"{name} needs a value.");

    public void ThrowIfNotPossibleIn(BuildPlace place)
    {
        string? refusal = Reviewers
            .Select(model => new Setup(model, new WithReviewer(model), ReviewMethod.WithoutSkills).RefusePlace(place))
            .FirstOrDefault(refusal => refusal.Length > 0);
        if (refusal is not null)
        {
            throw new FormatException(refusal);
        }
    }
}

public sealed record ReviewTestKind(
    string Option,
    string Case,
    Func<Ticket, bool> HasCases,
    Func<IReadOnlyList<ModelChoice>, IEnumerable<SkillSet>> ListTrialSkills,
    Func<ReviewBench, IReadOnlyList<ModelChoice>, Task<ReviewTestResult>> RunAsync)
{
    public static ReviewTestKind OfChanges { get; } = new ReviewTestKind(
        Option: ReviewCall.Option,
        Case: "case",
        HasCases: ReviewCases.HasPlanted,
        ListTrialSkills: StartCheckRequest.ListTrialSkills,
        RunAsync: (bench, reviewers) => new ReviewTest(bench).RunAsync(reviewers))
    {
        ThrowIfSpecMissing = tickets =>
        {
            Ticket[] reviewed = [.. tickets];
            Ticket.ThrowIfSpecMissing(reviewed);
            Ticket.ThrowIfFinalSpecMissing(reviewed);
        },
    };

    public Action<IEnumerable<Ticket>> ThrowIfSpecMissing { get; init; } = Ticket.ThrowIfSpecMissing;

    public string NoneToReview { get; init; } = "";
}
