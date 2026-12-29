namespace Toolshed.Tests.Hidden;

public class ReservationQueueTests
{
    private const string DrillId = "drill-1";
    private const string LadderId = "ladder-1";
    private const string AdaId = "member-1";
    private const string BenId = "member-2";
    private const string CaraId = "member-3";
    private const string DanaId = "member-4";
    private const string EliId = "member-5";
    private const int DaysUntilReturn = 5;
    private const int DaysUntilLateJoin = 2;
    private const int FirstPlaceLastDay = 3;
    private const int DayAfterFirstPlace = 4;
    private const int SecondPlaceLastDay = 6;
    private const int ThirdPlaceFirstDay = 7;
    private const int ThirdPlaceLastDay = 9;
    private const int WeeksLater = 30;

    private static readonly DateOnly Start = new DateOnly(year: 2026, month: 3, day: 2);
    private static readonly DateOnly ReturnDay = Start.AddDays(DaysUntilReturn);

    private readonly ReservationBook _reservations;
    private readonly LoanRegister _register;
    private readonly ReturnDesk _desk;

    public ReservationQueueTests()
    {
        ToolCatalogue catalogue = new ToolCatalogue();
        catalogue.Add(new Tool(Id: DrillId, Name: "Cordless Drill"));
        catalogue.Add(new Tool(Id: LadderId, Name: "Folding Ladder"));
        MemberList members = new MemberList();
        members.Add(new Member(Id: AdaId, Name: "Ada"));
        members.Add(new Member(Id: BenId, Name: "Ben"));
        members.Add(new Member(Id: CaraId, Name: "Cara"));
        members.Add(new Member(Id: DanaId, Name: "Dana"));
        members.Add(new Member(Id: EliId, Name: "Eli"));
        _reservations = new ReservationBook(catalogue, members, countOpenLoans: _ => 0);
        _register = new LoanRegister(catalogue, members, _reservations);
        _desk = new ReturnDesk(_register, new FeeLedger(), members);
    }

    [Fact]
    public void Assert_a_reserved_tool_takes_further_reservations()
    {
        ReserveResult first = Reserve(BenId, Start);
        ReserveResult second = Reserve(CaraId, Start);

        Assert.IsType<ReserveResult.Reserved>(first);
        Assert.IsType<ReserveResult.Reserved>(second);
        AssertHolder(BenId, Start);
    }

    [Fact]
    public void Assert_a_member_in_the_queue_cannot_reserve_again()
    {
        Reserve(BenId, Start);
        Reserve(CaraId, Start);

        ReserveResult first = Reserve(BenId, Start);
        ReserveResult second = Reserve(CaraId, Start);

        Assert.IsType<ReserveResult.AlreadyReserved>(first);
        Assert.IsType<ReserveResult.AlreadyReserved>(second);
    }

    [Fact]
    public void Assert_only_the_first_in_the_queue_can_borrow()
    {
        LendToAdaAndQueue(BenId, CaraId);
        ReturnDrill(ReturnDay);

        BorrowResult second = Borrow(CaraId, ReturnDay);
        BorrowResult stranger = Borrow(EliId, ReturnDay);
        BorrowResult first = Borrow(BenId, ReturnDay);

        Assert.IsType<BorrowResult.ToolReserved>(second);
        Assert.IsType<BorrowResult.ToolReserved>(stranger);
        Assert.IsType<BorrowResult.Borrowed>(first);
    }

    [Fact]
    public void Assert_the_queue_is_served_in_the_order_made()
    {
        LendToAdaAndQueue(BenId, CaraId, DanaId);
        ReturnDrill(ReturnDay);
        Borrow(BenId, ReturnDay);
        AssertHolder(CaraId, ReturnDay);
        ReturnDrill(Start.AddDays(WeeksLater));

        BorrowResult next = Borrow(CaraId, Start.AddDays(WeeksLater));

        Assert.IsType<BorrowResult.Borrowed>(next);
        AssertHolder(DanaId, Start.AddDays(WeeksLater));
    }

    [Fact]
    public void Assert_the_third_day_after_the_return_is_still_theirs()
    {
        LendToAdaAndQueue(BenId, CaraId);
        ReturnDrill(ReturnDay);

        BorrowResult borrowed = Borrow(BenId, ReturnDay.AddDays(FirstPlaceLastDay));

        Assert.IsType<BorrowResult.Borrowed>(borrowed);
    }

    [Fact]
    public void Assert_the_day_after_it_passes_to_the_next()
    {
        LendToAdaAndQueue(BenId, CaraId);
        ReturnDrill(ReturnDay);

        BorrowResult late = Borrow(BenId, ReturnDay.AddDays(DayAfterFirstPlace));
        BorrowResult next = Borrow(CaraId, ReturnDay.AddDays(DayAfterFirstPlace));

        Assert.IsType<BorrowResult.ToolReserved>(late);
        Assert.IsType<BorrowResult.Borrowed>(next);
    }

    [Fact]
    public void Assert_borrowing_after_a_place_ran_out_keeps_the_next_in_line()
    {
        LendToAdaAndQueue(BenId, CaraId, DanaId);
        ReturnDrill(ReturnDay);

        Borrow(CaraId, ReturnDay.AddDays(DayAfterFirstPlace));

        AssertHolder(DanaId, ReturnDay.AddDays(DayAfterFirstPlace));
    }

    [Fact]
    public void Assert_borrowing_ends_the_days_of_the_others()
    {
        LendToAdaAndQueue(BenId, CaraId);
        ReturnDrill(ReturnDay);

        Borrow(BenId, ReturnDay);

        AssertHolder(CaraId, ReturnDay.AddDays(WeeksLater));
    }

    [Fact]
    public void Assert_a_member_who_joins_after_the_return_has_the_next_days()
    {
        LendToAdaAndQueue(BenId);
        ReturnDrill(ReturnDay);

        Reserve(CaraId, ReturnDay.AddDays(DaysUntilLateJoin));

        AssertHolder(CaraId, ReturnDay.AddDays(SecondPlaceLastDay));
        AssertNoHolder(ReturnDay.AddDays(ThirdPlaceFirstDay));
    }

    [Fact]
    public void Assert_the_next_member_has_3_days()
    {
        LendToAdaAndQueue(BenId, CaraId, DanaId);
        ReturnDrill(ReturnDay);

        AssertHolder(CaraId, ReturnDay.AddDays(SecondPlaceLastDay));
        AssertHolder(DanaId, ReturnDay.AddDays(ThirdPlaceFirstDay));
    }

    [Fact]
    public void Assert_two_places_can_run_out_in_a_row()
    {
        LendToAdaAndQueue(BenId, CaraId, DanaId);
        ReturnDrill(ReturnDay);

        BorrowResult third = Borrow(DanaId, ReturnDay.AddDays(ThirdPlaceLastDay));

        Assert.IsType<BorrowResult.Borrowed>(third);
    }

    [Fact]
    public void Assert_the_tool_is_free_when_every_place_has_run_out()
    {
        LendToAdaAndQueue(BenId, CaraId);
        ReturnDrill(ReturnDay);

        AssertNoHolder(ReturnDay.AddDays(ThirdPlaceFirstDay));
        BorrowResult borrowed = Borrow(EliId, ReturnDay.AddDays(ThirdPlaceFirstDay));

        Assert.IsType<BorrowResult.Borrowed>(borrowed);
        AssertNoHolder(ReturnDay.AddDays(ThirdPlaceFirstDay));
    }

    [Fact]
    public void Assert_a_member_whose_place_ran_out_joins_the_end()
    {
        LendToAdaAndQueue(BenId, CaraId);
        ReturnDrill(ReturnDay);

        ReserveResult again = Reserve(BenId, ReturnDay.AddDays(DayAfterFirstPlace));

        Assert.IsType<ReserveResult.Reserved>(again);
        AssertHolder(CaraId, ReturnDay.AddDays(DayAfterFirstPlace));
        AssertHolder(BenId, ReturnDay.AddDays(ThirdPlaceFirstDay));
        AssertHolder(BenId, ReturnDay.AddDays(ThirdPlaceLastDay));
        AssertNoHolder(ReturnDay.AddDays(ThirdPlaceLastDay + 1));
    }

    [Fact]
    public void Assert_the_days_start_with_the_return()
    {
        LendToAdaAndQueue(BenId);
        AssertHolder(BenId, Start.AddDays(WeeksLater - 1));
        ReturnDrill(Start.AddDays(WeeksLater));

        BorrowResult borrowed = Borrow(BenId, Start.AddDays(WeeksLater + FirstPlaceLastDay));

        Assert.IsType<BorrowResult.Borrowed>(borrowed);
    }

    [Fact]
    public void Assert_a_reservation_for_a_tool_on_the_shelf_does_not_run_out()
    {
        Reserve(BenId, Start);

        AssertHolder(BenId, Start.AddDays(WeeksLater));
    }

    [Fact]
    public void Assert_a_return_with_nobody_waiting_starts_no_days()
    {
        LendToAdaAndQueue();
        ReturnDrill(ReturnDay);
        Reserve(BenId, ReturnDay.AddDays(1));

        AssertHolder(BenId, ReturnDay.AddDays(WeeksLater));
    }

    [Fact]
    public void Assert_a_reservation_after_the_queue_ran_out_does_not_run_out()
    {
        LendToAdaAndQueue(BenId);
        ReturnDrill(ReturnDay);

        ReserveResult later = Reserve(CaraId, ReturnDay.AddDays(ThirdPlaceFirstDay));

        Assert.IsType<ReserveResult.Reserved>(later);
        AssertHolder(CaraId, ReturnDay.AddDays(WeeksLater));
    }

    [Fact]
    public void Assert_a_return_starts_no_days_for_another_tool()
    {
        _reservations.Reserve(toolId: LadderId, memberId: CaraId, Start);
        LendToAdaAndQueue(BenId);

        ReturnDrill(ReturnDay);

        Assert.True(_reservations.TryGetHolder(LadderId, ReturnDay.AddDays(WeeksLater), out string? holder));
        Assert.Equal(CaraId, holder);
    }

    [Fact]
    public void Assert_cancelling_the_first_place_moves_the_next_up()
    {
        LendToAdaAndQueue(BenId, CaraId);
        ReturnDrill(ReturnDay);

        _reservations.Cancel(DrillId);

        AssertHolder(CaraId, ReturnDay);
        Assert.IsType<BorrowResult.Borrowed>(Borrow(CaraId, ReturnDay));
    }

    [Fact]
    public void Assert_cancelling_the_only_place_ends_the_days()
    {
        LendToAdaAndQueue(BenId);
        ReturnDrill(ReturnDay);
        _reservations.Cancel(DrillId);

        Reserve(CaraId, ReturnDay.AddDays(1));

        AssertHolder(CaraId, ReturnDay.AddDays(WeeksLater));
    }

    private void LendToAdaAndQueue(params string[] memberIds)
    {
        Borrow(AdaId, Start);
        Array.ForEach(memberIds, memberId => Reserve(memberId, Start));
    }

    private ReserveResult Reserve(string memberId, DateOnly day) =>
        _reservations.Reserve(toolId: DrillId, memberId: memberId, day);

    private BorrowResult Borrow(string memberId, DateOnly day) =>
        _register.Borrow(toolId: DrillId, memberId: memberId, day);

    private void ReturnDrill(DateOnly day) => _desk.Return(DrillId, day);

    private void AssertHolder(string expectedId, DateOnly day)
    {
        Assert.True(_reservations.TryGetHolder(DrillId, day, out string? holder));
        Assert.Equal(expectedId, holder);
    }

    private void AssertNoHolder(DateOnly day) => Assert.False(_reservations.TryGetHolder(DrillId, day, out string? _));
}
