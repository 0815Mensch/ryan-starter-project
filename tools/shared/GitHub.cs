using System.Text.Json;

namespace Tools;

internal static class GitHub
{
    public const string Remote = "origin";

    public const int ShortCommitLength = 7;

    private const int PageSize = 100;

    public static string FindRepository()
    {
        string url = ProgramRun.ReadOutput("git", "remote", "get-url", Remote).Trim().TrimEnd('/');
        string[] parts = url.Replace(':', '/').Split('/');
        if (parts.Length < 2)
        {
            throw new InvalidOperationException($"Cannot read the repository from the origin address {url}.");
        }

        string name = parts[^1].EndsWith(".git", StringComparison.Ordinal) ? parts[^1][..^4] : parts[^1];
        return $"{parts[^2]}/{name}";
    }

    public static string BuildApiPath(string repository, string resource) => $"repos/{repository}/{resource}";

    public static string ReadText(JsonElement element, string property) =>
        element.GetProperty(property).GetString() ?? "";

    public static JsonElement Read(string apiPath)
    {
        using JsonDocument document = JsonDocument.Parse(ProgramRun.ReadOutput("gh", "api", apiPath));
        return document.RootElement.Clone();
    }

    public static List<JsonElement> ReadList(string path, Func<JsonElement, JsonElement> findItems)
    {
        char separator = path.Contains('?', StringComparison.Ordinal) ? '&' : '?';
        List<JsonElement> all = [];
        int count;
        int page = 1;
        do
        {
            List<JsonElement> items =
                findItems(Read($"{path}{separator}per_page={PageSize}&page={page}")).EnumerateArray().ToList();
            all.AddRange(items);
            count = items.Count;
            page++;
        }
        while (count == PageSize);

        return all;
    }
}
