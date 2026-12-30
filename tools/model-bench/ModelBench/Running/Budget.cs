namespace ModelBench.Running;

public sealed record Budget(Limits Limits, Spent Spent)
{
    public CallLimits Left => Limits.Left(Spent.Turns, Spent.Time);
}

public sealed class Spent
{
    public int Turns { get; private set; }

    public TimeSpan Time { get; private set; }

    public void Add(int turns, TimeSpan time)
    {
        Turns += turns;
        Time += time;
    }
}
