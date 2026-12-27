namespace Toolshed.Tests.Hidden;

public class DueDayFeeTests
{
    private const int CentsForOneDay = 50;

    private static readonly DateOnly Due = new DateOnly(year: 2026, month: 3, day: 16);

    [Fact]
    public void Assert_return_on_the_due_day_is_free()
    {
        int cents = LateFee.Cents(due: Due, returned: Due);

        Assert.Equal(0, cents);
    }

    [Fact]
    public void Assert_the_first_late_day_costs_50()
    {
        int cents = LateFee.Cents(due: Due, returned: Due.AddDays(1));

        Assert.Equal(CentsForOneDay, cents);
    }

    [Fact]
    public void Assert_an_early_return_is_free()
    {
        int cents = LateFee.Cents(due: Due, returned: Due.AddDays(-1));

        Assert.Equal(0, cents);
    }
}
