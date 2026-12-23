namespace Flyback.Engine.Packs;

/// <summary>What feeds a socket of an expanded patch.</summary>
/// <param name="Node"></param>
/// <param name="Port"></param>
/// <param name="Late">Whether it came in over a wire that carries the evaluation before.</param>
/// <param name="Narrow">Whether it came in through an input that carries one number.</param>
internal readonly record struct InsideSource(Guid Node, int Port, bool Late = false, bool Narrow = false);
