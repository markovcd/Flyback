namespace Flyback.Engine.Language.Ast;

/// <summary>What <c>as</c> after a module's range says of the socket that turns through it.</summary>
public enum RangeWay
{
    /// <summary>Nothing: one number, inside the range, in decades where the range is wide.</summary>
    Plain,

    /// <summary><c>as whole</c>: it turns through whole numbers.</summary>
    Whole,

    /// <summary><c>as decades</c>: it turns by how many times as far, as a frequency is heard.</summary>
    Decades,

    /// <summary><c>as even</c>: it turns evenly, though its range is wide enough to turn in decades by itself.</summary>
    Even,

    /// <summary><c>as open</c>: a number past either end still means something, as a phase or a trigger's does.</summary>
    Open,

    /// <summary><c>as any</c>: it takes a color as it comes, where a range otherwise says one number.</summary>
    Any,
}
