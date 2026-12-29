namespace Toolshed.Tests.Hidden;

public sealed class ReservationsVanishTests : IDisposable
{
    private const string DrillId = "drill-1";
    private const string LadderId = "ladder-1";
    private const string AdaId = "member-1";
    private const string BenId = "member-2";

    private static readonly DateOnly FirstDay = new DateOnly(year: 2026, month: 3, day: 2);
    private static readonly DateOnly SecondDay = new DateOnly(year: 2026, month: 3, day: 3);

    private readonly string _folder;
    private readonly string _path;

    public ReservationsVanishTests()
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
    public void Assert_reservations_survive_a_restart()
    {
        Reservation reservation = new Reservation(ToolId: DrillId, MemberId: AdaId, Made: FirstDay);

        ShedState loaded = SaveAndRestart([reservation]);

        Assert.Equal([reservation], loaded.Reservations);
    }

    [Fact]
    public void Assert_their_order_and_day_survive()
    {
        Reservation first = new Reservation(ToolId: LadderId, MemberId: BenId, Made: SecondDay);
        Reservation second = new Reservation(ToolId: DrillId, MemberId: AdaId, Made: FirstDay);

        ShedState loaded = SaveAndRestart([first, second]);

        Assert.Equal([first, second], loaded.Reservations);
    }

    [Fact]
    public void Assert_a_file_without_reservations_loads()
    {
        File.WriteAllText(
            _path,
            """{"Tools":[{"Id":"drill-1","Name":"Cordless Drill"}],"Members":[],"Loans":[]}""");

        ShedState loaded = new ShedStore(_path).Load();

        Assert.Equal([new Tool(Id: DrillId, Name: "Cordless Drill")], loaded.Tools);
        Assert.Empty(loaded.Reservations);
    }

    private ShedState SaveAndRestart(IReadOnlyList<Reservation> reservations)
    {
        ShedState state = new ShedState(
            Tools: [new Tool(Id: DrillId, Name: "Cordless Drill"), new Tool(Id: LadderId, Name: "Folding Ladder")],
            Members: [new Member(Id: AdaId, Name: "Ada"), new Member(Id: BenId, Name: "Ben")],
            Loans: [])
        {
            Reservations = reservations,
        };
        new ShedStore(_path).Save(state);
        return new ShedStore(_path).Load();
    }
}
