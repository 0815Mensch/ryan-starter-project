namespace ModelBench.Sessions.Wrappers;

public enum Wrapper
{
    ClaudeCode,
    OpenCode,
    Codex,
    Pi,
    Qwen,
    Goose,
}

public abstract record WrapperChoice
{
    private protected WrapperChoice()
    {
    }
}

public sealed record NotNamed : WrapperChoice;

public sealed record Named(Wrapper Value) : WrapperChoice;

public sealed record Winners(Wrapper WithoutSkills, Wrapper WithSkills)
{
    public static readonly Winners NoneRecorded =
        new Winners(WithoutSkills: Wrapper.ClaudeCode, WithSkills: Wrapper.ClaudeCode);
}

public static class WrapperNames
{
    private static readonly Dictionary<Wrapper, string> Names = new Dictionary<Wrapper, string>
    {
        [Wrapper.ClaudeCode] = "claude",
        [Wrapper.OpenCode] = "opencode",
        [Wrapper.Codex] = "codex",
        [Wrapper.Pi] = "pi",
        [Wrapper.Qwen] = "qwen",
        [Wrapper.Goose] = "goose",
    };

    public static string NameOf(Wrapper wrapper) => Names[wrapper];

    public static Wrapper Parse(string name)
    {
        Wrapper[] named = [.. Names.Where(entry => entry.Value == name).Select(entry => entry.Key)];
        return named.Length == 1
            ? named[0]
            : throw new FormatException($"Not a wrapper: \"{name}\". It is one of {string.Join(", ", Names.Values)}.");
    }
}
