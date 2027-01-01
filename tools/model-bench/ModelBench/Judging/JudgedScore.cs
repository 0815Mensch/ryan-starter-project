namespace ModelBench.Judging;

public sealed record JudgedScore(string JudgeModel, IReadOnlyList<int> Points)
{
    public const int Needed = 3;

    private const int SumDecimals = 9;

    public decimal Mean => (decimal)Points.Sum() / Points.Count;

    public static int CountMissing(int stored) => Math.Max(0, Needed - stored);

    // A sum of means such as 4/3 ends a hair beside the whole number it stands for, which must not decide a tie.
    public static decimal RoundSum(decimal sum) => Math.Round(sum, SumDecimals);
}

public sealed record ReferenceScore(string Ticket, JudgedScore Score);
