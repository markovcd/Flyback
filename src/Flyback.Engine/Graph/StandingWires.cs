using Flyback.Core.Graph;

namespace Flyback.Engine.Graph;

/// <summary>
/// The wires of a patch that mean something: between two sockets that are there, and the
/// first into each. A file can hold others, damaged or saved with another version of a
/// module, and the compiler passes over those.
/// </summary>
internal static class StandingWires
{
    /// <summary><paramref name="patch"/> itself where all of its wires stand, and otherwise a copy with those that do.</summary>
    public static Patch Of(Patch patch, ModuleCatalog modules)
    {
        var nodes = patch.Nodes.ToDictionary(node => node.Id, node => modules.Get(node.TypeId));
        var taken = new HashSet<(Guid Node, int Port)>();

        var standing = patch.Connections
            .Where(wire => Has(wire.SourceNode, def => def.Outputs, wire.SourcePort)
                && Has(wire.TargetNode, def => def.Inputs, wire.TargetPort)
                && taken.Add((wire.TargetNode, wire.TargetPort)))
            .ToList();

        return standing.Count == patch.Connections.Count ? patch : patch.With(patch.Nodes, standing);

        bool Has(Guid node, Func<NodeDef, IReadOnlyList<PortSpec>> sockets, int port) =>
            nodes.TryGetValue(node, out var def) && port >= 0 && (def is null || port < sockets(def).Count);
    }
}
