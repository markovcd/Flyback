using System.Text.Json;
using System.Text.Json.Nodes;

namespace Flyback.Assist;

/// <summary>
/// What an endpoint said went wrong. Every provider puts it under <c>error</c>, and every
/// gateway in front of one is free not to.
/// </summary>
internal static class Refusal
{
    /// <summary>A body that gives a key twice would throw on its first read, so it is refused while parsing.</summary>
    private static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false };

    /// <summary>
    /// The <c>error</c> a body carries, whether the body is the object or a list of one, as Google
    /// sends. Null where it is not JSON or has none.
    /// </summary>
    public static JsonNode? Error(string body)
    {
        try
        {
            var root = JsonNode.Parse(body, documentOptions: Strict);

            return (root is JsonArray { Count: > 0 } several ? several[0] : root) is JsonObject whole ? whole["error"] : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The sentence in a body's <c>error</c>, which is either that or an object with a <c>message</c>. Null where there is none.</summary>
    public static string? Message(string body) => Error(body) is JsonObject said
        ? ReplyJson.Text(said["message"])
        : ReplyJson.Text(Error(body));

    /// <summary>
    /// The refusal in a line: its status, and whatever the endpoint said. A body that is neither JSON nor
    /// short is a gateway's page, which is not worth showing.
    /// </summary>
    public static string Complaint(int status, string body)
    {
        if ((Message(body) ?? Error(body)?.ToString()) is { } said) return $"{status}: {said}";

        return body.Length is > 0 and < 300 ? $"{status}: {body}" : $"the endpoint answered {status}.";
    }
}
