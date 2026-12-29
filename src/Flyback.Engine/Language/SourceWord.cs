using Flyback.Core.Graph;

namespace Flyback.Engine.Language;

/// <summary>A bare word that reads the patch's shared Time or Coordinates.</summary>
/// <param name="Output">The module output it reads.</param>
/// <param name="What">What it is, as a complaint or a hover says it.</param>
/// <param name="Help">What it gives.</param>
internal sealed record SourceWord(string Word, PortNormal Output, string What, string Help);
