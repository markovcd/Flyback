using System.Text.Json;
using System.Text.Json.Nodes;

namespace Flyback.Assist;

/// <summary>Reads a value out of what a provider sent, where any of it may be missing or of another kind.</summary>
internal static class ReplyJson
{
    /// <summary>The text in <paramref name="node"/>, or null where it is not text or is blank.</summary>
    public static string? Text(JsonNode? node)
    {
        var text = node?.GetValueKind() == JsonValueKind.String ? node.GetValue<string>() : null;

        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    /// <summary>The count in <paramref name="node"/>, or nought where it is not one.</summary>
    public static int Count(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<double>(out var count) && double.IsFinite(count)
            ? (int)Math.Clamp(count, 0, int.MaxValue)
            : 0;
}
