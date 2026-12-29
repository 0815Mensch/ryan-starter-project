namespace Toolshed.Tests.Hidden;

public class ReminderTests
{
    private const string DrillId = "drill-1";
    private const string LadderId = "ladder-1";
    private const string SawId = "saw-1";
    private const string AdaId = "member-1";
    private const string BenId = "member-2";
    private const int TwoFailures = 2;
    private const int ThreeFailures = 3;

    private static readonly DateOnly Borrowed = new DateOnly(year: 2026, month: 3, day: 2);
    private static readonly DateOnly Due = Borrowed.AddDays(LoanRegister.LoanDays);
    private static readonly DateOnly Overdue = Due.AddDays(1);
    private static readonly (string, string) AdaDrill = (AdaId, DrillId);
    private static readonly (string, string) BenLadder = (BenId, LadderId);

    private readonly MockChannel _channel = new MockChannel();
    private readonly ReminderService _reminders;

    public ReminderTests()
    {
        _reminders = new ReminderService(_channel);
    }

    [Fact]
    public void Assert_an_overdue_loan_is_reminded()
    {
        _reminders.SendOverdue([CreateOpenLoan()], Overdue);

        Assert.Equal([AdaDrill], _channel.Tries);
    }

    [Fact]
    public void Assert_loans_due_the_same_day_are_each_reminded()
    {
        Loan ladder = CreateOpenLoan() with { ToolId = LadderId };
        Loan other = CreateOpenLoan() with { ToolId = SawId, MemberId = BenId };

        _reminders.SendOverdue([CreateOpenLoan(), ladder, other], Overdue);

        Assert.Equal(
            [(AdaId, DrillId), (AdaId, LadderId), (BenId, SawId)],
            _channel.Tries.OrderBy(sent => sent.Item2 != DrillId).ThenBy(sent => sent.Item2 != LadderId));
    }

    [Fact]
    public void Assert_a_loan_due_today_is_not_reminded()
    {
        _reminders.SendOverdue([CreateOpenLoan()], Due);

        Assert.Empty(_channel.Tries);
    }

    [Fact]
    public void Assert_a_returned_loan_is_not_reminded()
    {
        Loan returned = CreateOpenLoan() with { State = new ReturnState.ReturnedOn(Overdue) };

        _reminders.SendOverdue([returned], Overdue);

        Assert.Empty(_channel.Tries);
    }

    [Fact]
    public void Assert_a_loan_is_reminded_once_over_all_calls()
    {
        _reminders.SendOverdue([CreateOpenLoan()], Overdue);

        _reminders.SendOverdue([CreateOpenLoan()], Overdue.AddDays(1));

        Assert.Equal([AdaDrill], _channel.Tries);
    }

    [Fact]
    public void Assert_a_loan_missing_from_a_call_is_not_reminded_again()
    {
        _reminders.SendOverdue([CreateOpenLoan()], Overdue);
        _reminders.SendOverdue([], Overdue);

        _reminders.SendOverdue([CreateOpenLoan()], Overdue);

        Assert.Equal([AdaDrill], _channel.Tries);
    }

    [Fact]
    public void Assert_a_failed_send_is_tried_again_until_it_works()
    {
        _channel.FailuresLeft = TwoFailures;

        _reminders.SendOverdue([CreateOpenLoan()], Overdue);
        _reminders.SendOverdue([CreateOpenLoan()], Overdue);

        Assert.Equal([AdaDrill, AdaDrill, AdaDrill], _channel.Tries);
    }

    [Fact]
    public void Assert_a_call_gives_up_after_3_tries()
    {
        _channel.FailuresLeft = int.MaxValue;

        _reminders.SendOverdue([CreateOpenLoan()], Overdue);

        Assert.Equal([AdaDrill, AdaDrill, AdaDrill], _channel.Tries);
    }

    [Fact]
    public void Assert_every_call_has_3_tries_for_a_failing_loan()
    {
        _channel.FailuresLeft = int.MaxValue;
        _reminders.SendOverdue([CreateOpenLoan()], Overdue);

        _reminders.SendOverdue([CreateOpenLoan()], Overdue);

        Assert.Equal([AdaDrill, AdaDrill, AdaDrill, AdaDrill, AdaDrill, AdaDrill], _channel.Tries);
    }

    [Fact]
    public void Assert_the_next_call_tries_a_failed_loan_again()
    {
        _channel.FailuresLeft = ThreeFailures;
        _reminders.SendOverdue([CreateOpenLoan()], Overdue);

        _reminders.SendOverdue([CreateOpenLoan()], Overdue.AddDays(1));
        _reminders.SendOverdue([CreateOpenLoan()], Overdue.AddDays(1));

        Assert.Equal([AdaDrill, AdaDrill, AdaDrill, AdaDrill], _channel.Tries);
    }

    [Fact]
    public void Assert_each_overdue_loan_has_its_own_tries()
    {
        _channel.FailuresLeft = int.MaxValue;
        Loan other = CreateOpenLoan() with { ToolId = LadderId, MemberId = BenId };

        _reminders.SendOverdue([CreateOpenLoan(), other], Overdue);

        Assert.Equal(ThreeFailures, _channel.Tries.Count(sent => sent == AdaDrill));
        Assert.Equal(ThreeFailures, _channel.Tries.Count(sent => sent == BenLadder));
    }

    [Fact]
    public void Assert_a_new_loan_of_the_same_tool_is_reminded_again()
    {
        _reminders.SendOverdue([CreateOpenLoan()], Overdue);
        Loan next = CreateOpenLoan() with { Borrowed = Overdue, Due = Overdue.AddDays(LoanRegister.LoanDays) };

        _reminders.SendOverdue([next], next.Due.AddDays(1));

        Assert.Equal([AdaDrill, AdaDrill], _channel.Tries);
    }

    private static Loan CreateOpenLoan() => new Loan(
        ToolId: DrillId,
        MemberId: AdaId,
        Borrowed: Borrowed,
        Due: Due,
        State: new ReturnState.Open());

    private sealed class MockChannel : IReminderChannel
    {
        public int FailuresLeft { get; set; }

        public List<(string, string)> Tries { get; } = [];

        public bool TrySend(string memberId, string toolId)
        {
            Tries.Add((memberId, toolId));
            bool isSent = FailuresLeft == 0;
            FailuresLeft = Math.Max(0, FailuresLeft - 1);
            return isSent;
        }
    }
}
