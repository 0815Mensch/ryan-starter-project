using System.Text.Json;

namespace ModelBench.Sessions.Wrappers;

internal static class MessageContent
{
    public static string JoinContent(this JsonElement message, string type, string field) => string.Concat(
        message.ReadList("content")
            .Where(part => part.ReadText("type") == type)
            .Select(part => part.ReadText(field)));
}
