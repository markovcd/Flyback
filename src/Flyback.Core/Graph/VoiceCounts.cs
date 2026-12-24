namespace Flyback.Core.Graph;

/// <summary>
/// How many voices each module in a patch runs: more than one downstream of a
/// module that starts a polyphonic wire, until something merges them — see
/// ADR-0174.
/// </summary>
/// <remarks>
/// Shared by the compiler, which lowers such a module once per voice, and the
/// canvas, which draws its wires as polyphonic. A wire carries the count of the
/// module it leaves, and one leaving a module switched off the count of whatever
/// that module hands on — see <see cref="LiveWire"/>.
/// </remarks>
internal static class VoiceCounts
{
    /// <summary>The most voices a wire carries, which is as many as MIDI plays at once.</summary>
    public const int Most = 8;

    /// <summary>The count of every module that runs more than one voice; every other runs one, and one switched off runs none.</summary>
    public static IReadOnlyDictionary<Guid, int> Of(Patch patch, ModuleCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(patch);
        ArgumentNullException.ThrowIfNull(catalog);

        var counts = new Dictionary<Guid, int>();
        var raised = new Queue<Guid>();

        foreach (var node in patch.Nodes)
        {
            if (node.Off || catalog.Get(node.TypeId)?.StartsVoices is not { } starts) continue;

            var count = Math.Clamp(starts(node), 1, Most);
            if (count <= 1) continue;

            counts[node.Id] = count;
            raised.Enqueue(node.Id);
        }

        if (raised.Count == 0) return counts;

        var nodes = patch.Nodes.ToDictionary(node => node.Id);
        var leaving = patch.Connections
            .Where(wire => nodes.GetValueOrDefault(wire.TargetNode) is { Off: false } target
                && catalog.Get(target.TypeId) is { } def && !Merges(def))
            .Select(wire => (From: Source(patch, catalog, nodes, wire), To: wire.TargetNode))
            .ToLookup(wire => wire.From, wire => wire.To);

        // Counts only rise, and only as far as the largest source, so this ends
        // however the patch loops.
        while (raised.Count > 0)
        {
            var from = raised.Dequeue();
            var count = counts[from];

            foreach (var to in leaving[from])
            {
                if (counts.GetValueOrDefault(to, 1) >= count) continue;

                counts[to] = count;
                raised.Enqueue(to);
            }
        }

        return counts;
    }

    /// <summary>How many voices arrive at every input more than one arrives at.</summary>
    public static IReadOnlyDictionary<(Guid Node, int Port), int> Arriving(Patch patch, ModuleCatalog catalog)
    {
        var counts = Of(patch, catalog);
        var arriving = new Dictionary<(Guid, int), int>();

        if (counts.Count == 0) return arriving;

        var nodes = patch.Nodes.ToDictionary(node => node.Id);

        foreach (var wire in patch.Connections)
            if (Source(patch, catalog, nodes, wire) is { } from && counts.TryGetValue(from, out var count))
                arriving[(wire.TargetNode, wire.TargetPort)] = count;

        return arriving;
    }

    /// <summary>The module switched on that <paramref name="wire"/> carries, or null where it carries none.</summary>
    private static Guid? Source(Patch patch, ModuleCatalog catalog, Dictionary<Guid, NodeInstance> nodes, Connection wire) =>
        nodes.GetValueOrDefault(wire.SourceNode) is { Off: false } ? wire.SourceNode : LiveWire.Of(patch, catalog, wire)?.SourceNode;

    /// <summary>
    /// Whether a module hears its inputs' voices summed into one. A chart or a
    /// meter does whether it says so or not: it records one signal.
    /// </summary>
    public static bool Merges(NodeDef def) => def.MergesVoices || def.TapsSignal || def.ChartsSignal;
}
