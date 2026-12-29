namespace Toolshed.Tests.Hidden;

public sealed class MemberDiscountTests : IDisposable
{
    private const string DrillId = "drill-1";
    private const string AdaId = "member-1";
    private const int ThreeDays = 3;
    private const int HalfFeeCents = 75;
    private const int FullFeeCents = 150;
    private const int NoOpenLoans = 0;

    private static readonly DateOnly Today = new DateOnly(year: 2026, month: 3, day: 2);
    private static readonly DateOnly DueDay = Today.AddDays(LoanRegister.LoanDays);

    private readonly string _folder;
    private readonly string _path;

    public MemberDiscountTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(_folder);
        _path = Path.Combine(_folder, "shed.json");
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Assert_a_discounted_member_pays_half_the_late_fee()
    {
        ReturnDesk desk = CreateDesk(out FeeLedger fees, out LoanRegister loans, adaHasDiscount: true);
        loans.Borrow(toolId: DrillId, memberId: AdaId, Today);

        desk.Return(DrillId, DueDay.AddDays(ThreeDays));

        Assert.Equal(HalfFeeCents, fees.BalanceCents(AdaId));
    }

    [Fact]
    public void Assert_a_member_without_discount_pays_the_full_late_fee()
    {
        ReturnDesk desk = CreateDesk(out FeeLedger fees, out LoanRegister loans, adaHasDiscount: false);
        loans.Borrow(toolId: DrillId, memberId: AdaId, Today);

        desk.Return(DrillId, DueDay.AddDays(ThreeDays));

        Assert.Equal(FullFeeCents, fees.BalanceCents(AdaId));
    }

    [Fact]
    public void Assert_a_discounted_return_on_the_due_day_is_free()
    {
        ReturnDesk desk = CreateDesk(out FeeLedger fees, out LoanRegister loans, adaHasDiscount: true);
        loans.Borrow(toolId: DrillId, memberId: AdaId, Today);

        desk.Return(DrillId, DueDay);

        Assert.Equal(0, fees.BalanceCents(AdaId));
    }

    [Fact]
    public void Assert_the_late_fee_of_a_discounted_member_is_half()
    {
        Member ada = new Member(Id: AdaId, Name: "Ada", HasDiscount: true);

        int cents = LateFee.Cents(DueDay, DueDay.AddDays(ThreeDays), ada);

        Assert.Equal(HalfFeeCents, cents);
    }

    [Fact]
    public void Assert_the_two_argument_late_fee_is_the_full_fee()
    {
        int cents = LateFee.Cents(DueDay, DueDay.AddDays(ThreeDays));

        Assert.Equal(FullFeeCents, cents);
    }

    [Fact]
    public void Assert_the_discount_survives_a_save_and_load()
    {
        ShedStore store = new ShedStore(_path);
        Member ada = new Member(Id: AdaId, Name: "Ada", HasDiscount: true);

        store.Save(new ShedState(Tools: [], Members: [ada], Loans: []));
        ShedState loaded = store.Load();

        Assert.Equal(ada, loaded.Members.Single());
    }

    [Fact]
    public void Assert_a_member_file_without_a_discount_loads_without_one()
    {
        File.WriteAllText(_path, """{"Tools":[],"Members":[{"Id":"member-1","Name":"Ada"}],"Loans":[]}""");

        ShedState loaded = new ShedStore(_path).Load();

        Assert.False(loaded.Members.Single().HasDiscount);
    }

    private static ReturnDesk CreateDesk(out FeeLedger fees, out LoanRegister loans, bool adaHasDiscount)
    {
        ToolCatalogue catalogue = new ToolCatalogue();
        catalogue.Add(new Tool(Id: DrillId, Name: "Cordless Drill"));
        MemberList members = new MemberList();
        members.Add(new Member(Id: AdaId, Name: "Ada", HasDiscount: adaHasDiscount));
        ReservationBook reservations = new ReservationBook(catalogue, members, countOpenLoans: _ => NoOpenLoans);
        loans = new LoanRegister(catalogue, members, reservations);
        fees = new FeeLedger();
        return new ReturnDesk(loans, fees, members);
    }
}
