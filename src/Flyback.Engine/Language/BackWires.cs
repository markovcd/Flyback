using Flyback.Core.Graph;

namespace Flyback.Engine.Language;

/// <summary>The wires a text draws with <c>&lt;-</c>, and the sockets they are on once its sums are folded.</summary>
internal sealed class BackWires
{
    private readonly List<Connection> written = [];

    public void Add(Connection wire) => written.Add(wire);

    /// <summary>
    /// The sockets of <paramref name="folded"/> they came to, in the order written, where
    /// <paramref name="drawn"/> is the wires before anything folded and <paramref name="into"/>
    /// every module that did.
    /// </summary>
    /// <remarks>
    /// An Expression reads one signal on one socket, however many inputs of the module it was
    /// had it. One that an ordinary wire had too is that wire's: a loop through it is cut elsewhere.
    /// </remarks>
    public IReadOnlyList<(Guid Node, int Port)> Sockets(IReadOnlyList<Connection> drawn, IReadOnlyDictionary<Guid, Guid> into, Patch folded)
    {
        if (written.Count == 0) return [];

        var forward = drawn.Except(written).Select(Ends).ToHashSet();
        var ports = folded.Connections.Where(wire => into.ContainsKey(wire.TargetNode)).ToDictionary(Ends, wire => wire.TargetPort);
        var sockets = new List<(Guid Node, int Port)>();

        foreach (var wire in written)
        {
            if (!into.ContainsKey(wire.TargetNode)) sockets.Add((wire.TargetNode, wire.TargetPort));
            else if (!forward.Contains(Ends(wire)) && ports.TryGetValue(Ends(wire), out var port)) sockets.Add((wire.TargetNode, port));
        }

        return [.. sockets.Distinct()];
    }

    private static (Guid Source, int Port, Guid Target) Ends(Connection wire) => (wire.SourceNode, wire.SourcePort, wire.TargetNode);
}
