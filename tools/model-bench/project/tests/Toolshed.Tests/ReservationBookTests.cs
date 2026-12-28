namespace Toolshed.Tests;

public class ReservationBookTests
{
    private static readonly DateOnly Today = LendingFixture.StartDay;

    private readonly ToolCatalogue _catalogue = LendingFixture.CreateCatalogue();
    private readonly MemberList _members = LendingFixture.CreateMembers();
    private readonly ReservationBook _reservations;
    private readonly LoanRegister _register;

    public ReservationBookTests()
    {
        _reservations = LendingFixture.CreateReservations(_catalogue, _members);
        _register = new LoanRegister(_catalogue, _members, _reservations);
    }

    [Fact]
    public void Assert_only_the_holder_can_borrow_a_reserved_tool()
    {
        _reservations.Reserve(toolId: LendingFixture.DrillId, memberId: LendingFixture.AdaId, Today);

        BorrowResult refused = _register.Borrow(
            toolId: LendingFixture.DrillId,
            memberId: LendingFixture.BenId,
            Today);
        BorrowResult borrowed = _register.Borrow(
            toolId: LendingFixture.DrillId,
            memberId: LendingFixture.AdaId,
            Today);

        Assert.IsType<BorrowResult.ToolReserved>(refused);
        Assert.IsType<BorrowResult.Borrowed>(borrowed);
        Assert.Empty(_reservations.All);
    }

    [Fact]
    public void Assert_an_unknown_tool_cannot_be_reserved()
    {
        ReserveResult result = _reservations.Reserve(
            toolId: LendingFixture.UnknownToolId,
            memberId: LendingFixture.AdaId,
            Today);

        Assert.IsType<ReserveResult.ToolUnknown>(result);
    }

    [Fact]
    public void Assert_an_unknown_member_cannot_reserve()
    {
        ReserveResult result = _reservations.Reserve(
            toolId: LendingFixture.DrillId,
            memberId: LendingFixture.UnknownMemberId,
            Today);

        Assert.IsType<ReserveResult.MemberUnknown>(result);
    }

    [Fact]
    public void Assert_a_second_reservation_is_refused()
    {
        ReserveResult first = _reservations.Reserve(
            toolId: LendingFixture.DrillId,
            memberId: LendingFixture.AdaId,
            Today);
        ReserveResult second = _reservations.Reserve(
            toolId: LendingFixture.DrillId,
            memberId: LendingFixture.BenId,
            Today);

        Assert.IsType<ReserveResult.Reserved>(first);
        Assert.IsType<ReserveResult.AlreadyReserved>(second);
    }

    [Fact]
    public void Assert_a_refused_second_reservation_keeps_the_first_holder()
    {
        _reservations.Reserve(toolId: LendingFixture.DrillId, memberId: LendingFixture.AdaId, Today);

        _reservations.Reserve(toolId: LendingFixture.DrillId, memberId: LendingFixture.BenId, Today);

        Assert.True(_reservations.TryGetHolder(LendingFixture.DrillId, out string? holder));
        Assert.Equal(LendingFixture.AdaId, holder);
        Assert.Single(_reservations.All);
    }
}
