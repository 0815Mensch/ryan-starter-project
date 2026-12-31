using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;

namespace ModelBench.Running;

public sealed record StageCall(IReadOnlyList<Wrapper> Wrappers, IReadOnlyList<ModelChoice> Models)
{
    public static Setup CreateSetup(ModelChoice model, Wrapper wrapper, ReviewMethod method)
    {
        Setup setup = new Setup(model, new NoReviewer(), method) { Wrapper = new Named(wrapper) };
        return setup.UsesSkills ? setup : setup.WithoutSkills();
    }

    public IEnumerable<Setup> ListSetups() =>
        Models.SelectMany(model => Wrappers.Select(wrapper => CreateSetup(model, wrapper, ReviewMethod.Handoff)));
}
