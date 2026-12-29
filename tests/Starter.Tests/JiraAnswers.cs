using System.Net;
using System.Text.Json.Nodes;

namespace Starter.Tests;

internal static class JiraAnswers
{
    public const string ReadIssue =
        "GET /rest/api/3/issue/ABC-12?fields=issuetype,status,assignee,summary,description";

    public const string ReadComments = "GET /rest/api/3/issue/ABC-12/comment?orderBy=-created&maxResults=100";

    public static void AnswerIssue(this MockServer jira, JsonObject description)
    {
        JsonObject fields = new JsonObject
        {
            ["issuetype"] = new JsonObject { ["name"] = "Story" },
            ["status"] = new JsonObject { ["name"] = "In Progress" },
            ["assignee"] = new JsonObject { ["displayName"] = "Lena Stove" },
            ["summary"] = "Make soup",
            ["description"] = description.DeepClone(),
        };
        jira.AnswerFields(ReadIssue, fields);
    }

    public static void AnswerFields(this MockServer jira, string request, JsonObject fields) =>
        jira.Answer(request, HttpStatusCode.OK, new JsonObject { ["fields"] = fields }.ToJsonString());

    public static void AnswerComments(this MockServer jira, int total, params JsonNode[] newestFirst)
    {
        JsonObject page = new JsonObject { ["total"] = total, ["comments"] = new JsonArray(newestFirst) };
        jira.Answer(ReadComments, HttpStatusCode.OK, page.ToJsonString());
    }
}
