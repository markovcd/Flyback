using System.Collections.Concurrent;

namespace Flyback.Engine.Packs;

/// <summary>A pack module's stencils, one for each way its choices combine: built already for an installed pack, and when first placed for a plugin's.</summary>
/// <param name="choices">The settings' names, in order.</param>
/// <param name="build">Builds the stencil for one of its choices for each setting.</param>
internal sealed class PackStencils(IReadOnlyList<string> choices, Func<IReadOnlyList<string>, PackStencil> build)
{
    private readonly ConcurrentDictionary<string, Lazy<PackStencil>> built = new(StringComparer.Ordinal);

    /// <summary>The settings' names, in order.</summary>
    public IReadOnlyList<string> Choices => choices;

    /// <summary>The stencil for <paramref name="chosen"/>, one of its choices for each setting.</summary>
    public PackStencil At(IReadOnlyList<string> chosen) =>
        built.GetOrAdd(Key(chosen), _ => new Lazy<PackStencil>(() => build(chosen))).Value;

    /// <summary>One setting's values joined into a key no choice can be confused with.</summary>
    public static string Key(IReadOnlyList<string> chosen) => string.Join('\u0001', chosen);
}
