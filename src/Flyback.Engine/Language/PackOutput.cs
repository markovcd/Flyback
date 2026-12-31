namespace Flyback.Engine.Language;

/// <summary>One output of a pack's module: its socket's name and what it gives.</summary>
/// <param name="Help">Its help line, or empty where the pack wrote none.</param>
/// <param name="Min">The low end of the range it stays in, or null where it has none.</param>
/// <param name="Max">The high end of that range, or null where it has none.</param>
/// <param name="Color">Whether it gives a color rather than a number.</param>
public sealed record PackOutput(string Name, string Help = "", float? Min = null, float? Max = null, bool Color = false);
