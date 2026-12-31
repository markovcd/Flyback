using Flyback.Engine.Language.Ast.Statements;

namespace Flyback.Engine.Language;

/// <summary>A <c>module</c> def a pack offers, with what its parameters and its <c>out</c> lines declare.</summary>
internal sealed record OfferedModule(DefStatement Def, IReadOnlyList<PackSocket> Sockets, IReadOnlyList<PackChoice> Choices, IReadOnlyList<PackOutput> Outputs);
