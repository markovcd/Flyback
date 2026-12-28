using Flyback.Core.Graph;

namespace Flyback.Engine.Language;

/// <summary>The bare words that read the patch's shared Time and Coordinates: <c>t</c>, <c>x</c>, <c>y</c> and the rest.</summary>
internal static class SourceWords
{
    private static readonly Dictionary<string, PortNormal> Read = Words();

    /// <summary>The module output <paramref name="word"/> reads, or null where it is not one of these words.</summary>
    public static PortNormal? Of(string word) => Read.TryGetValue(word, out var output) ? output : null;

    private static Dictionary<string, PortNormal> Words()
    {
        var outputs = NodeCatalog.BuiltIn.Require(SourceModules.CoordTypeId).Outputs;
        var words = new Dictionary<string, PortNormal>(StringComparer.Ordinal) { ["t"] = Sockets.Clock };

        for (var i = 0; i < outputs.Count; i++) words[outputs[i].Name] = new PortNormal(SourceModules.CoordTypeId, i);

        return words;
    }
}
