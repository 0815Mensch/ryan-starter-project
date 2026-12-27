namespace Toolshed.Tests;

public class LateFeeTests
{
    private const int ThreeDays = 3;
    private const int ThreeDaysLateCents = 150;

    private static readonly DateOnly Due = new DateOnly(year: 2026, month: 3, day: 16);

    [Fact]
    public void Assert_three_days_late_cost_150_cents()
    {
        int cents = LateFee.Cents(due: Due, returned: Due.AddDays(ThreeDays));

        Assert.Equal(ThreeDaysLateCents, cents);
    }

    [Fact]
    public void Assert_a_return_before_the_due_day_costs_nothing()
    {
        int cents = LateFee.Cents(due: Due, returned: Due.AddDays(-ThreeDays));

        Assert.Equal(0, cents);
    }
}
