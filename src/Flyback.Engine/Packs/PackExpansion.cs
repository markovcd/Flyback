using Flyback.Core.Graph;

namespace Flyback.Engine.Packs;

/// <summary>
/// A patch with each placed pack module swapped for a copy of the modules it is made of,
/// wired where its sockets were, so the compiler only ever sees built-in and plugin modules.
/// </summary>
/// <remarks>
/// What an input holds, and what a module switched off hands on, are the compiler's to say:
/// this only moves them to where they are read.
/// </remarks>
internal sealed class PackExpansion
{
    private readonly ModuleCatalog catalog;

    // The patch as it is heard, its buses wires.
    private readonly Patch joined;

    // The copy, whose modules and wires are swapped one placed module at a time.
    private readonly Patch patch;

    private readonly HashSet<(Guid Node, int Port)> delayed = [];
    private readonly HashSet<(Guid Node, int Port)> narrowed = [];
    private readonly Dictionary<Guid, (Guid Node, int Port)[]> outlets = [];

    // The clock and the coordinates that placed modules' unwired inputs read, one of each however many read it.
    private readonly Dictionary<string, Guid> sources = new(StringComparer.Ordinal);

    private PackExpansion(Patch drawn, ModuleCatalog catalog)
    {
        this.catalog = catalog;
        joined = Buses.Joined(drawn);
        patch = drawn.With([.. drawn.Nodes], [.. drawn.Connections]);
        delayed.UnionWith(Cycles.Backwards(joined).Select(wire => (wire.TargetNode, wire.TargetPort)));
    }

    /// <summary><paramref name="patch"/> itself where it holds no pack module switched on, else an expanded copy; the original is never changed.</summary>
    public static Expansion Expand(Patch patch, ModuleCatalog catalog)
    {
        var placed = patch.Nodes
            .Where(node => !node.Off)
            .Select(node => (Node: node, Def: catalog.Get(node.TypeId)))
            .Where(p => p.Def is not null && PackModules.Offers(p.Def))
            .ToList();

        if (placed.Count == 0) return new Expansion(patch, patch, new HashSet<(Guid, int)>(), new HashSet<(Guid, int)>(), new Dictionary<Guid, (Guid, int)[]>());

        var expansion = new PackExpansion(patch, catalog);

        foreach (var (node, def) in placed) expansion.Swap(node, def!, PackModules.StencilOf(def!, node)!);

        return new Expansion(expansion.patch, patch, expansion.delayed, expansion.narrowed, expansion.outlets);
    }

    private void Swap(NodeInstance node, NodeDef def, PackStencil stencil)
    {
        var feeding = def.Inputs.Select((spec, port) => Feeding(node, port, spec)).ToArray();

        patch.Nodes.Remove(node);
        patch.Connections.RemoveAll(w => w.TargetNode == node.Id);
        delayed.RemoveWhere(socket => socket.Node == node.Id);
        narrowed.RemoveWhere(socket => socket.Node == node.Id);

        var inside = Copy(node, def, stencil, feeding);
        var outputs = Enumerable.Range(0, inside.Length).Select(output => Outside(node, inside, output)).ToArray();

        outlets.TryAdd(node.Id, [.. outputs.Select(output => (output.Node, output.Port))]);

        // In the place each had, since the first of two wires into one socket is the one that is read.
        patch.Connections.RemoveAll(w => w.SourceNode == node.Id && (w.SourcePort < 0 || w.SourcePort >= outputs.Length));

        for (var i = 0; i < patch.Connections.Count; i++)
            if (patch.Connections[i] is var wire && wire.SourceNode == node.Id)
                patch.Connections[i] = Joined(outputs[wire.SourcePort], wire.TargetNode, wire.TargetPort);
    }

    /// <summary>What feeds an input of a placed module over a wire, or null where nothing does.</summary>
    private InsideSource? Feeding(NodeInstance node, int port, PortSpec spec)
    {
        if (patch.IncomingTo(node.Id, port) is not { } wire) return null;
        if (LiveWire.Of(joined, catalog, joined.IncomingTo(node.Id, port)) is null) return null;

        return new InsideSource(
            wire.SourceNode,
            wire.SourcePort,
            Late: delayed.Contains((node.Id, port)),
            Narrow: narrowed.Contains((node.Id, port)) || spec.Kind == PortKind.Scalar);
    }

    /// <summary>Copies the body in, each input's readers wired to what feeds it or resting as it does, and answers with what each output comes from.</summary>
    private InsideSource[] Copy(NodeInstance node, NodeDef def, PackStencil stencil, InsideSource?[] feeding)
    {
        var sockets = stencil.Sockets.Select((id, i) => (id, i)).ToDictionary(p => p.id, p => p.i);
        var results = stencil.Results.Select((id, i) => (id, i)).ToDictionary(p => p.id, p => p.i);
        var copies = new Dictionary<Guid, NodeInstance>(stencil.Inner.Nodes.Count);
        var held = new Dictionary<int, InsideSource>();
        var outputs = new InsideSource?[def.Outputs.Count];

        patch.Nodes.EnsureCapacity(patch.Nodes.Count + stencil.Inner.Nodes.Count);
        patch.Connections.EnsureCapacity(patch.Connections.Count + stencil.Inner.Connections.Count);

        foreach (var inner in stencil.Inner.Nodes)
        {
            if (sockets.ContainsKey(inner.Id) || results.ContainsKey(inner.Id)) continue;

            var copy = inner.Clone(Inside(node.Id, inner.Id));
            copy.X = node.X;
            copy.Y = node.Y;
            patch.Nodes.Add(copy);
            copies[inner.Id] = copy;
        }

        foreach (var wire in stencil.Inner.Connections)
        {
            var inner = copies.GetValueOrDefault(wire.SourceNode);
            var input = inner is null ? sockets[wire.SourceNode] : -1;

            if (results.TryGetValue(wire.TargetNode, out var output))
            {
                outputs[output] = inner is null ? Fed(input) : new InsideSource(inner.Id, wire.SourcePort);
                continue;
            }

            var reader = copies[wire.TargetNode];

            if (stencil.Delayed.Contains((wire.TargetNode, wire.TargetPort))) delayed.Add((reader.Id, wire.TargetPort));

            if (inner is not null) patch.Connections.Add(new Connection(inner.Id, wire.SourcePort, reader.Id, wire.TargetPort));
            else if (feeding[input] is null && def.Inputs[input].NormalledTo is null && catalog.Require(reader.TypeId).Inputs[wire.TargetPort].NormalledTo is null) Rests(input).On(reader, wire.TargetPort);
            else patch.Connections.Add(Joined(Fed(input), reader.Id, wire.TargetPort));
        }

        // A result nothing wires is the number its body ended with.
        return [.. outputs.Select((output, i) => output is { } given
            ? given with { Narrow = given.Narrow || def.Outputs[i].Kind == PortKind.Scalar }
            : Value(node, stencil.Results[i], new Resting(stencil.Inner.Find(stencil.Results[i])!.InputValues[0], null)))];

        Resting Rests(int input) => Resting.Of(node, input, def.Inputs[input]);

        // What feeds an input, or a module giving what it rests on, for a reader that takes that only over a wire.
        InsideSource Fed(int input)
        {
            if (feeding[input] is { } fed) return fed;
            if (held.TryGetValue(input, out var source)) return source;

            return held[input] = def.Inputs[input].NormalledTo is { } normal
                ? new InsideSource(Source(node, stencil.Sockets[input], normal.TypeId), normal.Port)
                : Value(node, stencil.Sockets[input], Rests(input));
        }
    }

    /// <summary>
    /// Where an output really comes from: one that hands on an input the module feeds itself is
    /// what that output gives, and nought where it only goes round.
    /// </summary>
    private InsideSource Outside(NodeInstance node, InsideSource[] outputs, int output)
    {
        var from = outputs[output];

        for (var step = 0; from.Node == node.Id; step++)
        {
            if (step > outputs.Length || from.Port < 0 || from.Port >= outputs.Length)
                return Value(node, new Guid(output, 0, 0, new byte[8]), new Resting(0f, null));

            var next = outputs[from.Port];
            from = next with { Late = from.Late || next.Late, Narrow = from.Narrow || next.Narrow };
        }

        return from;
    }

    /// <summary>A module inside <paramref name="node"/>, told from the others there by <paramref name="inner"/>, that gives what <paramref name="resting"/> says.</summary>
    private InsideSource Value(NodeInstance node, Guid inner, Resting resting)
    {
        var value = NodeInstance.Create(catalog.Require(SourceModules.ValueTypeId), node.X, node.Y, Inside(node.Id, inner));

        resting.On(value, 0);
        patch.Nodes.Add(value);
        return new InsideSource(value.Id, 0);
    }

    /// <summary>The one module of <paramref name="typeId"/> the expansion reads for every unwired input that rests on it, placed the first time one does.</summary>
    private Guid Source(NodeInstance node, Guid inner, string typeId)
    {
        if (sources.TryGetValue(typeId, out var placed)) return placed;

        var source = NodeInstance.Create(catalog.Require(typeId), node.X, node.Y, Inside(node.Id, inner));

        patch.Nodes.Add(source);
        return sources[typeId] = source.Id;
    }

    /// <summary>The wire from <paramref name="source"/> into a socket, which is then as late and as narrow as what it carries.</summary>
    private Connection Joined(InsideSource source, Guid target, int port)
    {
        if (source.Late) delayed.Add((target, port));
        if (source.Narrow) narrowed.Add((target, port));

        return new Connection(source.Node, source.Port, target, port);
    }

    /// <summary>The identity of one module inside a placed one, the same at every compile so what it remembers carries over.</summary>
    private static Guid Inside(Guid placed, Guid inner)
    {
        Span<byte> bytes = stackalloc byte[16];
        placed.TryWriteBytes(bytes);
        var (a, b) = (BitConverter.ToUInt64(bytes[..8]), BitConverter.ToUInt64(bytes[8..]));
        inner.TryWriteBytes(bytes);
        var (c, d) = (BitConverter.ToUInt64(bytes[..8]), BitConverter.ToUInt64(bytes[8..]));

        var high = Mix(a ^ Mix(c ^ 0x9E3779B97F4A7C15UL));
        var low = Mix(b ^ Mix(d ^ high));

        BitConverter.TryWriteBytes(bytes[..8], high);
        BitConverter.TryWriteBytes(bytes[8..], low);
        return new Guid(bytes);
    }

    /// <summary>SplitMix64's finalizer: every bit of the input moves every bit of the output.</summary>
    private static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
