namespace Flyback.Core.Graph;

/// <summary>
/// One patch's modules and wires, looked up rather than searched for. Of the patch as it was
/// when this was made, so it is kept only while nothing changes it.
/// </summary>
internal sealed class WiringIndex : IWiring
{
    private readonly Dictionary<Guid, NodeInstance> nodes;
    private readonly Dictionary<(Guid Node, int Port), Connection> wires;

    public WiringIndex(Patch patch)
    {
        nodes = new(patch.Nodes.Count);
        wires = new(patch.Connections.Count);

        // The first of two is the one a search finds.
        foreach (var node in patch.Nodes) nodes.TryAdd(node.Id, node);
        foreach (var wire in patch.Connections) wires.TryAdd((wire.TargetNode, wire.TargetPort), wire);
    }

    public NodeInstance? Find(Guid id) => nodes.GetValueOrDefault(id);

    public Connection? IncomingTo(Guid node, int port) => wires.GetValueOrDefault((node, port));
}
