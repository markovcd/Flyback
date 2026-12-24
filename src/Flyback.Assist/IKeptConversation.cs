using System.Text.Json;
using System.Text.Json.Nodes;

namespace Flyback.Assist;

/// <summary>A conversation held as a list of turns, which can take up the list another one saved.</summary>
internal interface IKeptConversation : IModelConversation
{
    /// <summary>
    /// Takes up what <see cref="IPatchSession.Save"/> wrote, before anything has been asked here. False for
    /// anything else, which leaves this conversation as empty as it was.
    /// </summary>
    bool Take(string saved);

    /// <summary>
    /// Adds the turns in <paramref name="saved"/> to <paramref name="turns"/>, or none of them where it is not a
    /// list whose every turn says a role that <paramref name="fits"/>. One that did not would be a 400 on the first
    /// request, a worse way to find out than not carrying it on.
    /// </summary>
    protected static bool Take(string saved, JsonArray turns, Predicate<string> fits)
    {
        try
        {
            if (JsonNode.Parse(saved) is not JsonArray kept || !kept.All(turn => Role(turn) is { } role && fits(role))) return false;

            foreach (var turn in kept) turns.Add(turn!.DeepClone());

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>Whose a turn is, or null for one that does not say.</summary>
    static string? Role(JsonNode? turn) =>
        turn is JsonObject said && said["role"] is JsonValue role && role.TryGetValue<string>(out var whose) ? whose : null;
}
