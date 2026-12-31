using Flyback.Core.Graph;

namespace Flyback.Engine.Language;

/// <summary>One socket of a pack's module: a parameter that offers no choices.</summary>
/// <param name="Default">What it holds with no wire.</param>
/// <param name="Min">The low end of its range, or null where it has none.</param>
/// <param name="Max">The high end of its range, or null where it has none.</param>
/// <param name="Help">What it is for, or empty.</param>
public sealed record PackSocket(string Name, float Default, float? Min = null, float? Max = null, string Help = "")
{
    /// <summary>How its number is shown and typed: a note or a time where its default is written as one.</summary>
    public PortDisplay Display { get; init; }

    /// <summary>How far above its low end it starts to turn in decades, 0 where it turns evenly, and null where the text leaves that to how wide its range is.</summary>
    public float? Knee { get; init; }

    /// <summary>Whether a number past either end of its range still means something.</summary>
    public bool Open { get; init; }

    /// <summary>Whether it takes a color as it comes, though it has a range.</summary>
    public bool Any { get; init; }

    /// <summary>What it reads with no wire, where its default is the clock or a coordinate rather than a number.</summary>
    public PortNormal? Rests { get; init; }

    /// <summary>Whether it takes a color and has no number of its own.</summary>
    public bool Color { get; init; }
}
