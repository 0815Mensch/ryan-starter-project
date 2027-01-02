using System.Text;

namespace ModelBench.Judging;

internal static class ScoredSize
{
    public const string TooLongPrompt = "the prompt is too long for the judge";

    private const int MaxBytesOfOthers = 250_000;

    private const int MaxPromptBytes = 4 * 1024 * 1024;

    public static bool FitsInOneGroup(IEnumerable<IScoredText> others) =>
        others.Sum(other => CountBytes(other.Text)) <= MaxBytesOfOthers;

    public static bool IsTooLong(string prompt) =>
        prompt.Length > MaxPromptBytes || CountBytes(prompt) > MaxPromptBytes;

    private static long CountBytes(string text) => Encoding.UTF8.GetByteCount(text);
}
