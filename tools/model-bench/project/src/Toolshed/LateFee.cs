namespace Toolshed;

public static class LateFee
{
    public const int CentsPerDay = 50;

    public static int Cents(DateOnly due, DateOnly returned) =>
        Math.Max(0, returned.DayNumber - due.DayNumber) * CentsPerDay;
}
