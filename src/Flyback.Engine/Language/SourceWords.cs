using Flyback.Core.Graph;

namespace Flyback.Engine.Language;

/// <summary>The bare words that read the patch's shared Time and Coordinates: <c>t</c>, <c>x</c>, <c>y</c> and the rest.</summary>
internal static class SourceWords
{
    /// <summary>Every one of them, the clock first.</summary>
    public static IReadOnlyList<SourceWord> All { get; } =
    [
        new("t", NodeCatalog.Clock, "the clock", "Seconds since the patch started playing."),
        .. NodeCatalog.BuiltIn.Require(SourceModules.CoordTypeId).Outputs.Select((output, port) =>
            new SourceWord(output.Name, new PortNormal(SourceModules.CoordTypeId, port), "one of the picture's coordinates", output.Help)),
    ];

    /// <summary><paramref name="word"/> as one of these, or null where it is not.</summary>
    public static SourceWord? Of(string? word) => All.FirstOrDefault(source => source.Word == word);

    /// <summary>The word that reads <paramref name="output"/>, or null where none does.</summary>
    public static SourceWord? Reading(PortNormal output) => All.FirstOrDefault(source => source.Output == output);
}
