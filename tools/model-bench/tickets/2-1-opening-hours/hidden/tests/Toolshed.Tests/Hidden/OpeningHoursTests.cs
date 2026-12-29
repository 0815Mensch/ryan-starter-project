namespace Toolshed.Tests.Hidden;

public class OpeningHoursTests
{
    private const string MondayLine = "Mon 09:00-17:00";
    private const string TuesdayLine = "Tue 10:00-12:30";
    private const string UnknownDayLine = "Funday 09:00-17:00";
    private const string MissingClosingTimeLine = "Tue 09:00";
    private const string EmptyLine = "";
    private const string SecondLine = "line 2";
    private const string DaytimeHours = "09:00-17:00";

    private static readonly TimeOnly MondayOpens = new TimeOnly(hour: 9, minute: 0);
    private static readonly TimeOnly MondayCloses = new TimeOnly(hour: 17, minute: 0);
    private static readonly TimeOnly TuesdayOpens = new TimeOnly(hour: 10, minute: 0);
    private static readonly TimeOnly TuesdayCloses = new TimeOnly(hour: 12, minute: 30);
    private static readonly TimeOnly Noon = new TimeOnly(hour: 12, minute: 0);

    [Fact]
    public void Assert_a_listed_day_is_open_between_its_times()
    {
        OpeningHours hours = OpeningHours.Parse($"{MondayLine}\n{TuesdayLine}");

        Assert.True(hours.IsOpen(DayOfWeek.Monday, MondayOpens));
        Assert.True(hours.IsOpen(DayOfWeek.Monday, Noon));
        Assert.True(hours.IsOpen(DayOfWeek.Monday, MondayCloses.AddMinutes(-1)));
        Assert.False(hours.IsOpen(DayOfWeek.Monday, MondayOpens.AddMinutes(-1)));
        Assert.True(hours.IsOpen(DayOfWeek.Tuesday, TuesdayOpens));
        Assert.False(hours.IsOpen(DayOfWeek.Tuesday, TuesdayOpens.AddMinutes(-1)));
    }

    [Fact]
    public void Assert_the_closing_time_is_closed()
    {
        OpeningHours hours = OpeningHours.Parse($"{MondayLine}\n{TuesdayLine}");

        Assert.False(hours.IsOpen(DayOfWeek.Monday, MondayCloses));
        Assert.False(hours.IsOpen(DayOfWeek.Tuesday, TuesdayCloses));
    }

    [Fact]
    public void Assert_an_unlisted_day_is_closed()
    {
        OpeningHours hours = OpeningHours.Parse(MondayLine);

        Assert.False(hours.IsOpen(DayOfWeek.Sunday, Noon));
    }

    [Fact]
    public void Assert_windows_line_ends_work()
    {
        OpeningHours hours = OpeningHours.Parse($"{MondayLine}\r\n{TuesdayLine}\r\n");

        Assert.True(hours.IsOpen(DayOfWeek.Monday, Noon));
        Assert.True(hours.IsOpen(DayOfWeek.Tuesday, TuesdayOpens));
        Assert.False(hours.IsOpen(DayOfWeek.Tuesday, TuesdayCloses));
    }

    [Theory]
    [InlineData("Mon", DayOfWeek.Monday)]
    [InlineData("Tue", DayOfWeek.Tuesday)]
    [InlineData("Wed", DayOfWeek.Wednesday)]
    [InlineData("Thu", DayOfWeek.Thursday)]
    [InlineData("Fri", DayOfWeek.Friday)]
    [InlineData("Sat", DayOfWeek.Saturday)]
    [InlineData("Sun", DayOfWeek.Sunday)]
    public void Assert_every_day_name_opens_its_day(string dayName, DayOfWeek day)
    {
        OpeningHours hours = OpeningHours.Parse($"{dayName} {DaytimeHours}");

        Assert.True(hours.IsOpen(day, Noon));
    }

    [Theory]
    [InlineData(UnknownDayLine)]
    [InlineData(MissingClosingTimeLine)]
    [InlineData(EmptyLine)]
    public void Assert_a_bad_line_is_named_by_number(string badLine)
    {
        string text = $"{MondayLine}\n{badLine}\n{TuesdayLine}";

        FormatException error = Assert.Throws<FormatException>(() => OpeningHours.Parse(text));

        Assert.Contains(SecondLine, error.Message, StringComparison.Ordinal);
    }
}
