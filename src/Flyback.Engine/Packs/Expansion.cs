using Flyback.Core.Graph;

namespace Flyback.Engine.Packs;

/// <summary>A patch with no pack module left in it, and what the compiler still has to know of where they stood.</summary>
/// <param name="Patch">The expanded patch, or the one given where it placed no pack module.</param>
/// <param name="Drawn">The patch given, where a wire still ends on a placed module's own socket and so on its range.</param>
/// <param name="Delayed">
/// The sockets whose wires close a loop round a placed module, so the wire that carries the
/// evaluation before is the one the canvas draws that way and never one inside the module.
/// </param>
/// <param name="Narrowed">The sockets fed through a placed module's input that carries one number, so a color is narrowed there as a plugin's input narrows it.</param>
/// <param name="Outlets">For each placed module switched on, the inside socket each of its outputs comes from.</param>
internal sealed record Expansion(
    Patch Patch,
    Patch Drawn,
    IReadOnlySet<(Guid Node, int Port)> Delayed,
    IReadOnlySet<(Guid Node, int Port)> Narrowed,
    IReadOnlyDictionary<Guid, (Guid Node, int Port)[]> Outlets);
