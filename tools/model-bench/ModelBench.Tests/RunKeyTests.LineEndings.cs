using ModelBench.Copies;
using ModelBench.Running;

namespace ModelBench.Tests;

public sealed partial class RunKeyTests
{
    [Fact]
    public void Assert_the_line_endings_of_the_checkout_keep_the_key()
    {
        RunInputs inputs = CreateInputs(Skilled);
        ReviewCase reviewCase = new ReviewCase("case", [inputs.Ticket.StartDiff], new Planted.None())
        {
            FinalSpecFile = Path.Combine(inputs.Ticket.Folder, "final-spec.md"),
        };
        RunKey before = RunKey.Of(inputs);
        RunKey caseBefore = RunKey.ForCase(before, reviewCase);

        int rewritten = Directory
            .EnumerateFiles(inputs.Files.Root, "*", SearchOption.AllDirectories)
            .Where(file => !file.Contains(".git" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Count(UseWindowsLineEnds);

        RunKey after = RunKey.Of(inputs);
        Assert.NotEqual(0, rewritten);
        Assert.Equal(before, after);
        Assert.Equal(caseBefore, RunKey.ForCase(after, reviewCase));
    }

    private static bool UseWindowsLineEnds(string file)
    {
        string text = File.ReadAllText(file);
        File.WriteAllText(file, text.Replace("\n", "\r\n", StringComparison.Ordinal));
        return text.Contains('\n', StringComparison.Ordinal);
    }
}
