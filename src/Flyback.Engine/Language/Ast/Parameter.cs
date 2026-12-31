namespace Flyback.Engine.Language.Ast;

/// <summary>One parameter of a <c>def</c>, with what a call that leaves it out gets.</summary>
/// <param name="Default">A number, a note, a duration, a text or, for a module, what its socket reads or takes; null where every call must say.</param>
public sealed record Parameter(string Name, Expr? Default, int Line, int Column)
{
    /// <summary>
    /// What follows <c>in</c> after the default: a range (<c>0..100</c>) a module's socket turns
    /// through, or a list (<c>[16, 32, 64]</c>) of the choices a module's setting offers; null for neither.
    /// </summary>
    public Expr? Within { get; init; }

    /// <summary>What <c>as</c> after a module's range says of its socket.</summary>
    public RangeWay Way { get; init; }

    /// <summary>Where <c>as decades from</c> says the decades start, or null.</summary>
    public Expr? From { get; init; }

    /// <summary>What a module's socket or setting is for, from the text that ends it, or empty.</summary>
    public string Help { get; init; } = "";

    /// <summary>Whether <c>standard</c> stands where the help would, asking for the words every socket of its name has.</summary>
    public bool Standard { get; init; }
}
