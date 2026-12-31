using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed record ReviewCall(IReadOnlyList<ModelChoice> Reviewers, IReadOnlyList<string> Options)
{
    public const string Option = "--review-test";

    public static ReviewCall Read(IReadOnlyList<string> arguments)
    {
        List<ModelChoice> reviewers = [];
        List<string> options = [];
        Queue<string> left = new Queue<string>(arguments);
        while (left.TryDequeue(out string? name))
        {
            if (name != Option && !SharedOptions.All.Contains(name))
            {
                throw new FormatException(
                    $"{Option} takes no {name}: it reviews every case of every ticket with each model named.");
            }

            string value = ReadValue(name, left);
            if (name == Option)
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
