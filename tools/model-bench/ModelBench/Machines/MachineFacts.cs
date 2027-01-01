namespace ModelBench.Machines;

public sealed record MachineFacts(
    string Os,
    string Processor,
    string RamBytes,
    IReadOnlyList<GraphicsCard> GraphicsCards)
{
    public const string UnknownText = "unknown";

    public static MachineFacts Unknown { get; } =
        new MachineFacts(UnknownText, UnknownText, UnknownText, [GraphicsCard.Unknown]);

    public static string OrUnknown(string text) => text.Trim() is { Length: > 0 } read ? read : UnknownText;

    public static string NumberOrUnknown(string text) =>
        text.Trim() is { Length: > 0 } read && read.All(char.IsAsciiDigit) && read.Any(digit => digit != '0')
            ? read
            : UnknownText;
}

public sealed record GraphicsCard(string Name, string VramBytes, string Driver)
{
    public static GraphicsCard Unknown { get; } =
        new GraphicsCard(MachineFacts.UnknownText, MachineFacts.UnknownText, MachineFacts.UnknownText);
}
