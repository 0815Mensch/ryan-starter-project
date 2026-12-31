using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed record StageCall(IReadOnlyList<Wrapper> Wrappers, IReadOnlyList<ModelChoice> Models)
{
    public static Setup CreateSetup(ModelChoice model, Wrapper wrapper, ReviewMethod method) =>
        new Setup(model, new NoReviewer(), method) { Wrapper = new Named(wrapper) };

    public IEnumerable<Setup> ListSetups() =>
        Models.SelectMany(model => Wrappers.Select(wrapper => CreateSetup(model, wrapper, ReviewMethod.Handoff)));
}
