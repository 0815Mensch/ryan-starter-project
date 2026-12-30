using ModelBench.Copies;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed record RehearsalPlan(ModelChoice Model, Ticket Ticket, Limits Limits, string ResultsFolder)
{
    public const string StoreFolder = "rehearsal";

    public static readonly Limits ShortLimits = new Limits(Turns: 5, SessionMinutes: 3, BuildMinutes: 10);

    public IReadOnlyList<Setup> Setups =>
    [
        .. Enum.GetValues<Wrapper>()
            .SelectMany(wrapper => Enum.GetValues<ReviewMethod>().Select(method => CreateSetup(wrapper, method)))
            .Where(setup => setup.RefuseUnbuilt().Length == 0),
    ];

    private Setup CreateSetup(Wrapper wrapper, ReviewMethod method) =>
        new Setup(Model, new NoReviewer(), method) { Wrapper = new Named(wrapper) };
}
