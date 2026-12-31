namespace Starter.Tests;

internal static class JiraUsers
{
    public const string LenaId = "5b10ac8d82e05b22cc7d4ef5";

    public const string OtherLenaId = "6c21bd9e93f16c33dd8e5f06";

    public const string LenaName = "Lena Stove";

    public static string SearchAssignable(string scope) =>
        $"GET /rest/api/3/user/assignable/search?{scope}&maxResults=1000";

    public static string UserJson(string accountId, string displayName) =>
        $$"""{"accountId":"{{accountId}}","displayName":"{{displayName}}","active":true}""";

    public static string Users(params string[] users) => "[" + string.Join(",", users) + "]";
}
