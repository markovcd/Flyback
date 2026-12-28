namespace Flyback.Engine.Language;

/// <summary>What a number a pack declares is worth, and how it was written.</summary>
internal sealed record NumberWritten(double Amount, NumberStyle Style);
