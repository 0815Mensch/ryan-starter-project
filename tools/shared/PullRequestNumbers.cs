using System.Globalization;

namespace Tools;

internal static class PullRequestNumbers
{
    private const int NoNumber = 0;

    public static int Run(string[] arguments, Func<List<int>, int> report)
    {
        ILookup<int, string> byNumber = arguments.ToLookup(ReadNumber);
        string[] notNumbers = byNumber[NoNumber].ToArray();
        if (notNumbers.Length > 0)
        {
            Console.WriteLine($"Not a pull request number: {string.Join(", ", notNumbers)}");
            return 1;
        }

        return report(byNumber.Select(group => group.Key).ToList());
    }

    public static PullRequestChoice<T> Choose<T>(List<T> listed, List<int> numbers, Func<T, int> readNumber)
    {
        List<T> chosen = numbers.Count == 0
            ? listed
            : listed.Where(pullRequest => numbers.Contains(readNumber(pullRequest))).ToList();
        return new PullRequestChoice<T>(chosen, Missing: numbers.Except(chosen.Select(readNumber)).ToList());
    }

    private static int ReadNumber(string argument) =>
        int.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : NoNumber;
}

internal sealed record PullRequestChoice<T>(List<T> Chosen, List<int> Missing);
