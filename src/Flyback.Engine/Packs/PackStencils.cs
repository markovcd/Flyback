namespace Flyback.Engine.Packs;

/// <summary>A pack module's stencils, one for each way its choices combine.</summary>
/// <param name="Choices">The settings' names, in order.</param>
/// <param name="Built">Each stencil by <see cref="Key"/>: built already for an installed pack, and when first placed for a plugin's.</param>
internal sealed record PackStencils(IReadOnlyList<string> Choices, IReadOnlyDictionary<string, Lazy<PackStencil>> Built)
{
    /// <summary>The stencil for <paramref name="chosen"/>, one of its choices for each setting.</summary>
    public PackStencil At(IReadOnlyList<string> chosen) => Built[Key(chosen)].Value;

    /// <summary>One setting's values joined into a key no choice can be confused with.</summary>
    public static string Key(IReadOnlyList<string> chosen) => string.Join('\u0001', chosen);
}
