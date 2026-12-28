using System.Globalization;

namespace Tools;

internal static class PullRequestNumbers
{
    public static int Run(string[] arguments, Func<List<int>, int> report)
    {
        string[] notNumbers = arguments.Where(argument => !IsNumber(argument)).ToArray();
        if (notNumbers.Length > 0)
        {
            Console.WriteLine($"Not a pull request number: {string.Join(", ", notNumbers)}");
            return 1;
        }

        return report(arguments.Select(Parse).Distinct().ToList());
    }

    public static PullRequestChoice<T> Choose<T>(List<T> listed, List<int> numbers, Func<T, int> readNumber)
    {
        List<T> chosen = numbers.Count == 0
            ? listed
            : listed.Where(pullRequest => numbers.Contains(readNumber(pullRequest))).ToList();
        return new PullRequestChoice<T>(chosen, Missing: numbers.Except(chosen.Select(readNumber)).ToList());
    }

    private static bool IsNumber(string argument) =>
        int.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number > 0;

    private static int Parse(string argument) => int.Parse(argument, CultureInfo.InvariantCulture);
}

internal sealed record PullRequestChoice<T>(List<T> Chosen, List<int> Missing);
