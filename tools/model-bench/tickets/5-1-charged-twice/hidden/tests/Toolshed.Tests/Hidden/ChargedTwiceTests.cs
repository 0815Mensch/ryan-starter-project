namespace Toolshed.Tests.Hidden;

public class ChargedTwiceTests
{
    private const string DrillId = "drill-1";
    private const string AdaId = "member-1";
    private const int DaysLate = 3;
    private const int ThreeDaysLateCents = 150;

    private static readonly DateOnly Borrowed = new DateOnly(year: 2026, month: 3, day: 2);
    private static readonly DateOnly ReturnedLate = Borrowed.AddDays(LoanRegister.LoanDays + DaysLate);

    private readonly FeeLedger _fees = new FeeLedger();
    private readonly LoanRegister _register;
    private readonly ReturnDesk _desk;

    public ChargedTwiceTests()
    {
        ToolCatalogue catalogue = new ToolCatalogue();
        catalogue.Add(new Tool(Id: DrillId, Name: "Cordless Drill"));
        MemberList members = new MemberList();
        members.Add(new Member(Id: AdaId, Name: "Ada"));
        ReservationBook reservations = new ReservationBook(catalogue, members, countOpenLoans: _ => 0);
        _register = new LoanRegister(catalogue, members, reservations);
        _desk = new ReturnDesk(_register, _fees, members);
    }

    [Fact]
    public void Assert_a_second_return_charges_nothing()
    {
        Borrow(Borrowed);
        _desk.Return(DrillId, ReturnedLate);

        ReturnResult second = _desk.Return(DrillId, ReturnedLate.AddDays(1));

        Assert.IsType<ReturnResult.NotOnLoan>(second);
        Assert.Equal(ThreeDaysLateCents, _fees.BalanceCents(AdaId));
    }

    [Fact]
    public void Assert_a_loan_returned_on_time_is_never_charged()
    {
        Borrow(Borrowed);
        _desk.Return(DrillId, Borrowed.AddDays(LoanRegister.LoanDays));

        _desk.Return(DrillId, ReturnedLate);

        Assert.Equal(0, _fees.BalanceCents(AdaId));
    }

    [Fact]
    public void Assert_a_loan_put_back_as_returned_is_not_charged()
    {
        _register.Restore(new Loan(
            ToolId: DrillId,
            MemberId: AdaId,
            Borrowed: Borrowed,
            Due: Borrowed.AddDays(LoanRegister.LoanDays),
            State: new ReturnState.ReturnedOn(ReturnedLate)));

        _desk.Return(DrillId, ReturnedLate.AddDays(1));

        Assert.Equal(0, _fees.BalanceCents(AdaId));
    }

    [Fact]
    public void Assert_a_late_return_is_charged_once()
    {
        Borrow(Borrowed);

        _desk.Return(DrillId, ReturnedLate);

        Assert.Equal(ThreeDaysLateCents, _fees.BalanceCents(AdaId));
    }

    [Fact]
    public void Assert_a_later_loan_is_charged_again()
    {
        Borrow(Borrowed);
        _desk.Return(DrillId, ReturnedLate);
        Borrow(ReturnedLate);

        _desk.Return(DrillId, ReturnedLate.AddDays(LoanRegister.LoanDays + DaysLate));

        Assert.Equal(ThreeDaysLateCents + ThreeDaysLateCents, _fees.BalanceCents(AdaId));
    }

    private void Borrow(DateOnly day) => _register.Borrow(toolId: DrillId, memberId: AdaId, day);
}
