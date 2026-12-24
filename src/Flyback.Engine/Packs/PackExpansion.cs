using Flyback.Core.Graph;

namespace Flyback.Engine.Packs;

/// <summary>
/// A patch with each placed pack module swapped for a copy of the modules it is made of,
/// wired where its sockets were, so the compiler only ever sees built-in and plugin modules.
/// </summary>
internal static class PackExpansion
{
    /// <summary><paramref name="patch"/> itself where it holds no pack module, else an expanded copy; the original is never changed.</summary>
    public static Expansion Expand(Patch patch, ModuleCatalog catalog)
    {
        var placed = patch.Nodes
            .Select(node => (Node: node, Def: catalog.Get(node.TypeId)))
            .Where(p => p.Def is not null && PackModules.Offers(p.Def))
            .ToList();

        var delayed = new HashSet<(Guid Node, int Port)>();
        var narrowed = new HashSet<(Guid Node, int Port)>();
        var outlets = new Dictionary<Guid, (Guid Node, int Port)[]>();

        if (placed.Count == 0) return new Expansion(patch, patch, delayed, narrowed, outlets);

        delayed.UnionWith(Cycles.BackwardsThroughBuses(patch).Select(wire => (wire.TargetNode, wire.TargetPort)));

        var nodes = patch.Nodes.ToList();
        var wires = patch.Connections.ToList();

        foreach (var (node, def) in placed) Swap(node, def!, PackModules.StencilOf(def!, node)!, nodes, wires, delayed, narrowed, catalog, outlets);

        return new Expansion(patch.With(nodes, wires), patch, delayed, narrowed, outlets);
    }

    private static void Swap(
        NodeInstance node,
        NodeDef def,
        PackStencil stencil,
        List<NodeInstance> nodes,
        List<Connection> wires,
        HashSet<(Guid Node, int Port)> delayed,
        HashSet<(Guid Node, int Port)> narrowed,
        ModuleCatalog catalog,
        Dictionary<Guid, (Guid Node, int Port)[]> outlets)
    {
        // A file may wire a socket twice, or name one this version of the pack does not have.
        var feeding = wires.Where(w => w.TargetNode == node.Id && w.TargetPort >= 0 && w.TargetPort < def.Inputs.Count)
            .DistinctBy(w => w.TargetPort)
            .ToDictionary(w => w.TargetPort, w => new InsideSource(
                w.SourceNode,
                w.SourcePort,
                Late: delayed.Contains((w.TargetNode, w.TargetPort)),
                Narrow: narrowed.Contains((w.TargetNode, w.TargetPort)) || (!node.Off && def.Inputs[w.TargetPort].Kind == PortKind.Scalar)));
        var outputs = new InsideSource?[def.Outputs.Count];

        nodes.Remove(node);
        wires.RemoveAll(w => w.TargetNode == node.Id);
        delayed.RemoveWhere(socket => socket.Node == node.Id);
        narrowed.RemoveWhere(socket => socket.Node == node.Id);

        if (node.Off)
        {
            for (var output = 0; output < outputs.Length; output++)
                outputs[output] = feeding.TryGetValue(def.Through(output), out var through) ? through : Silent(output);
        }
        else
        {
            Copy(node, def, stencil, feeding, outputs, nodes, wires, delayed, narrowed, catalog);
        }

        for (var output = 0; output < outputs.Length; output++) outputs[output] = Outside(output);

        if (!node.Off) outlets.TryAdd(node.Id, [.. outputs.Select(output => (output!.Value.Node, output.Value.Port))]);

        var leaving = wires.Where(w => w.SourceNode == node.Id).ToList();

        foreach (var wire in leaving)
        {
            wires.Remove(wire);

            if (wire.SourcePort >= 0 && wire.SourcePort < outputs.Length && outputs[wire.SourcePort] is { } from) Join(from, wire.TargetNode, wire.TargetPort, wires, delayed, narrowed);
        }

        // An output that hands on an input the module feeds itself is what that output gives, and
        // nought where it only goes round.
        InsideSource Outside(int output)
        {
            var from = outputs[output]!.Value;

            for (var step = 0; from.Node == node.Id; step++)
            {
                if (step > outputs.Length || from.Port < 0 || from.Port >= outputs.Length) return Silent(output);

                var next = outputs[from.Port]!.Value;
                from = next with { Late = from.Late || next.Late, Narrow = from.Narrow || next.Narrow };
            }

            return from;
        }

        // A module switched off with nothing to hand on gives nought.
        InsideSource Silent(int output)
        {
            var held = NodeInstance.Create(catalog.Require(SourceModules.ValueTypeId), node.X, node.Y, Inside(node.Id, new Guid(output, 0, 0, new byte[8])));
            held.InputValues[0] = 0f;
            nodes.Add(held);
            return new InsideSource(held.Id, 0);
        }
    }

    private static void Join(
        InsideSource source,
        Guid target,
        int port,
        List<Connection> wires,
        HashSet<(Guid Node, int Port)> delayed,
        HashSet<(Guid Node, int Port)> narrowed)
    {
        wires.Add(new Connection(source.Node, source.Port, target, port));

        if (source.Late) delayed.Add((target, port));
        if (source.Narrow) narrowed.Add((target, port));
    }

    private static void Copy(
        NodeInstance node,
        NodeDef def,
        PackStencil stencil,
        Dictionary<int, InsideSource> feeding,
        InsideSource?[] outputs,
        List<NodeInstance> nodes,
        List<Connection> wires,
        HashSet<(Guid Node, int Port)> delayed,
        HashSet<(Guid Node, int Port)> narrowed,
        ModuleCatalog catalog)
    {
        var sockets = stencil.Sockets.Select((id, i) => (id, i)).ToDictionary(p => p.id, p => p.i);
        var results = stencil.Results.Select((id, i) => (id, i)).ToDictionary(p => p.id, p => p.i);
        var copies = new Dictionary<Guid, Guid>();

        foreach (var inner in stencil.Inner.Nodes)
        {
            if (sockets.ContainsKey(inner.Id) || results.ContainsKey(inner.Id)) continue;

            var copy = inner.Clone(Inside(node.Id, inner.Id));
            copy.X = node.X;
            copy.Y = node.Y;
            nodes.Add(copy);
            copies[inner.Id] = copy.Id;
        }

        foreach (var wire in stencil.Inner.Connections)
        {
            if (results.TryGetValue(wire.TargetNode, out var output))
            {
                outputs[output] = sockets.TryGetValue(wire.SourceNode, out var straight)
                    ? Fed(straight)
                    : new InsideSource(copies[wire.SourceNode], wire.SourcePort);
                continue;
            }

            var target = copies[wire.TargetNode];

            if (!sockets.TryGetValue(wire.SourceNode, out var input))
            {
                wires.Add(new Connection(copies[wire.SourceNode], wire.SourcePort, target, wire.TargetPort));
            }
            else if (feeding.TryGetValue(input, out var source))
            {
                Join(source, target, wire.TargetPort, wires, delayed, narrowed);
            }
            else
            {
                var reads = nodes.Single(n => n.Id == target);

                // A socket that rests on a signal reads a number only from a wire.
                if (catalog.Require(reads.TypeId).Inputs[wire.TargetPort].NormalledTo is not null)
                {
                    Join(Held(input), target, wire.TargetPort, wires, delayed, narrowed);
                }
                else Rest(reads, wire.TargetPort, input);
            }
        }

        // A result nothing wires is the number its body ended with.
        for (var output = 0; output < outputs.Length; output++)
        {
            if (outputs[output] is not null) continue;

            var result = stencil.Inner.Nodes.Single(n => n.Id == stencil.Results[output]);
            var held = NodeInstance.Create(catalog.Require(SourceModules.ValueTypeId), node.X, node.Y, Inside(node.Id, result.Id));
            held.InputValues[0] = result.InputValues[0];
            nodes.Add(held);
            outputs[output] = new InsideSource(held.Id, 0);
        }

        // An output wired straight from an input is what feeds that input, or the number it holds.
        InsideSource Fed(int input) => feeding.TryGetValue(input, out var source) ? source : Held(input);

        // A module inside giving the number an unwired input rests on.
        InsideSource Held(int input)
        {
            var id = Inside(node.Id, stencil.Sockets[input]);

            if (nodes.All(n => n.Id != id))
            {
                var held = NodeInstance.Create(catalog.Require(SourceModules.ValueTypeId), node.X, node.Y, id);
                Rest(held, 0, input);
                nodes.Add(held);
            }

            return new InsideSource(id, 0);
        }

        // Rests a socket inside where an unwired input does: on its number, or the panel knob it follows.
        void Rest(NodeInstance inside, int port, int input)
        {
            inside.InputValues[port] = input < node.InputValues.Length ? node.InputValues[input] : def.Inputs[input].Default;

            if (ControlMap.Of(node, input) is { } link) ControlMap.Link(inside, port, link);
        }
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
