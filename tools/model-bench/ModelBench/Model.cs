namespace ModelBench;

public sealed record Model(string Name, string Level)
{
    public static readonly IReadOnlyList<string> Efforts = ["low", "medium", "high", "xhigh", "max"];

    private static readonly string[] CloudNames = ["haiku", "sonnet", "opus", "fable"];

    public bool IsCloud => IsCloudName(Name);

    public static bool IsCloudName(string name) =>
        CloudNames.Contains(name) || name.StartsWith("claude-", StringComparison.Ordinal);

    public static Model Parse(string text)
    {
        var parts = text.Split('@');
        if (parts.Length > 2 || string.IsNullOrWhiteSpace(parts[0]))
        {
            throw new FormatException($"'{text}' is not model@level.");
        }

        var lowest = IsCloudName(parts[0]) ? "low" : "nothink";
        var level = parts.Length == 2 ? parts[1] : lowest;
        var isSwitch = level is "think" or "nothink";
        var isKnown = Efforts.Contains(level) || (isSwitch && !IsCloudName(parts[0]));
        return isKnown
            ? new Model(parts[0], level)
            : throw new FormatException($"'{level}' is not a level of {parts[0]}.");
    }

    public override string ToString() => $"{Name}@{Level}";
}
