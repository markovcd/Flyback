namespace Flyback.Core.Graph;

/// <summary>Which modules feed which, over the wires and the buses, and what lies along the way.</summary>
/// <remarks>
/// A Receive is fed by the Send its bus is heard from. A wire into an input that a module switched off
/// does not hand on feeds nothing.
/// </remarks>
internal sealed class Feeds
{
    private readonly ILookup<Guid, Guid> into;
    private readonly ILookup<Guid, Guid> from;

    public Feeds(Patch patch, ModuleCatalog modules)
    {
        var sends = Buses.Sends(patch);

        var wires = patch.Connections
            .Where(wire => patch.Find(wire.TargetNode) is { } target
                && (!target.Off || modules.Get(target.TypeId) is { } def && def.HandsOn(wire.TargetPort)))
            .Select(wire => (From: wire.SourceNode, To: wire.TargetNode));

        var buses = patch.Nodes
            .Where(node => node is { TypeId: BusModules.ReceiveTypeId, Off: false })
            .Select(receive => (Send: sends.GetValueOrDefault(BusModules.BusOf(receive)!), Receive: receive))
            .Where(bus => bus.Send is { Off: false })
            .Select(bus => (From: bus.Send!.Id, To: bus.Receive.Id));

        var all = wires.Concat(buses).ToList();

        into = all.ToLookup(feed => feed.To, feed => feed.From);
        from = all.ToLookup(feed => feed.From, feed => feed.To);
    }

    /// <summary>Everything that feeds <paramref name="these"/>, however far back, and them.</summary>
    public HashSet<Guid> Upstream(IEnumerable<Guid> these) => Along(into, these);

    /// <summary>Everything <paramref name="these"/> feed, however far on, and them.</summary>
    public HashSet<Guid> Downstream(IEnumerable<Guid> these) => Along(from, these);

    private static HashSet<Guid> Along(ILookup<Guid, Guid> next, IEnumerable<Guid> these)
    {
        var seen = new HashSet<Guid>(these);
        var waiting = new Stack<Guid>(seen);

        while (waiting.TryPop(out var node))
            foreach (var one in next[node])
                if (seen.Add(one)) waiting.Push(one);

        return seen;
    }
}
