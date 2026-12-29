namespace Toolshed.Tests.Hidden;

public class GraceAndCapTests
{
    private const int CentsPerDay = 50;
    private const int GraceDays = 2;
    private const int CapCents = 500;
    private const int OtherCentsPerDay = 30;
    private const int DaysToTheCap = 12;
    private const int DaysFarPastTheCap = 40;

    private static readonly DateOnly Due = new DateOnly(year: 2026, month: 3, day: 16);

    private static readonly FeeRules Rules =
        new FeeRules(CentsPerDay: CentsPerDay, GraceDays: GraceDays, CapCents: CapCents);

    [Fact]
    public void Assert_the_last_grace_day_is_free() => Assert.Equal(0, ChargeAfterDays(GraceDays));

    [Fact]
    public void Assert_the_first_day_after_the_grace_days_costs_the_rate() =>
        Assert.Equal(CentsPerDay, ChargeAfterDays(GraceDays + 1));

    [Fact]
    public void Assert_the_fee_reaches_the_cap() => Assert.Equal(CapCents, ChargeAfterDays(DaysToTheCap));

    [Fact]
    public void Assert_the_fee_stops_at_the_cap() => Assert.Equal(CapCents, ChargeAfterDays(DaysFarPastTheCap));

    [Fact]
    public void Assert_an_early_return_is_free() => Assert.Equal(0, ChargeAfterDays(-1));

    [Fact]
    public void Assert_the_rate_is_taken_from_the_rules()
    {
        FeeRules otherRules = Rules with { CentsPerDay = OtherCentsPerDay };

        int cents = LateFee.Cents(due: Due, returned: Due.AddDays(GraceDays + 1), rules: otherRules);

        Assert.Equal(OtherCentsPerDay, cents);
    }

    private static int ChargeAfterDays(int days) => LateFee.Cents(due: Due, returned: Due.AddDays(days), rules: Rules);
}
