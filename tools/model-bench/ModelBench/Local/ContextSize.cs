using ModelBench.Sessions;

namespace ModelBench.Local;

public static class ContextSize
{
    public const int Minimum = 64_000;

    public static async Task ThrowIfTooSmallAsync(
        IEnumerable<ModelChoice> models,
        Func<ModelChoice, Task<LoadedModel>> loadAsync)
    {
        List<string> tooSmall = [];
        foreach (ModelChoice model in models.Where(model => model.IsLocal).DistinctBy(model => model.Name))
        {
            int size = (await loadAsync(model)).ContextSize;
            if (size < Minimum)
            {
                tooSmall.Add($"{model.Name} ({size} tokens)");
            }
        }

        if (tooSmall.Count > 0)
        {
            throw new InvalidOperationException(
                $"A local model needs a context size of at least {Minimum} tokens, and is loaded with less: "
                + $"{string.Join(", ", tooSmall)}. Make a copy of the model with a larger context built in "
                + "(PARAMETER num_ctx, see the README section Models in testing) and run that name.");
        }
    }
}
