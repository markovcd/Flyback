using Flyback.Engine.Language.Ast.Expressions;

namespace Flyback.Engine.Language.Ast;

/// <summary>One <c>out name = value "help"</c> line ending a module's body: an output with its name and help.</summary>
/// <param name="Help">What it gives, or empty where the line says nothing.</param>
public sealed record NamedOutput(string Name, string Help, int Line, int Column)
{
    /// <summary>The range written after <c>in</c>, or null.</summary>
    public RangeExpr? Within { get; init; }

    /// <summary>Whether <c>as color</c> says it gives one.</summary>
    public bool Color { get; init; }

    /// <summary>Whether <c>standard</c> stands where the help would, asking for the words every output of its name has.</summary>
    public bool Standard { get; init; }
}
