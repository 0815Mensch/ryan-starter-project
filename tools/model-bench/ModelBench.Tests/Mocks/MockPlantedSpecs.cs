using System.Globalization;
using ModelBench.Copies;

namespace ModelBench.Tests.Mocks;

internal static class MockPlantedSpecs
{
    public const string Defect = "The fee the ticket asks for is missing.";

    public static void Write(Ticket ticket)
    {
        foreach (int number in Enumerable.Range(1, 2))
        {
            string planted = Path.Combine(
                ticket.Folder,
                "spec-planted-" + number.ToString(CultureInfo.InvariantCulture));
            TestFile.Write(planted + ".diff", ChangeSpec(ticket, number));
            TestFile.Write(planted + ".md", Defect + "\n");
        }
    }

    private static string ChangeSpec(Ticket ticket, int number) =>
        $"""
        --- a/specs/{ticket.Name}/spec.md
        +++ b/specs/{ticket.Name}/spec.md
        @@ -1 +1 @@
        -{MockRepository.SpecText}
        +{MockRepository.SpecText}, planted {number.ToString(CultureInfo.InvariantCulture)}

        """.ReplaceLineEndings("\n");
}
