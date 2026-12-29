namespace Flyback.Core.Graph;

/// <summary>
/// Which wires in a patch run backwards. A patch may hold a loop, and what makes
/// one legal is that exactly one wire round it carries the previous evaluation
/// instead of this one — see ADR-0075.
/// </summary>
/// <remarks>
/// Shared by the compiler, the canvas, the layout and the text language. The
/// walk goes back from the Output in socket order, as the compiler resolves, so
/// the cut wire is a chain's return. Rooting at the Output rather than list
/// order keeps a drag on the canvas from moving the cut; unreachable modules are
/// walked afterwards in a stable order.
/// </remarks>
internal static class Cycles
{
    /// <summary>
    /// The wires that close a loop, or an empty set for the usual patch that has
    /// none.
    /// </summary>
    /// <param name="patch"></param>
    /// <param name="already">Sockets whose wires run backwards whatever the walk finds, so a loop through one is cut there and nowhere else.</param>
    public static IReadOnlySet<Connection> Backwards(Patch patch, IReadOnlySet<(Guid Node, int Port)>? already = null)
    {
        ArgumentNullException.ThrowIfNull(patch);

        var backwards = new HashSet<Connection>();
        var into = new Dictionary<Guid, List<Connection>>();

        foreach (var wire in patch.Connections)
        {
            if (already?.Contains((wire.TargetNode, wire.TargetPort)) == true)
            {
                backwards.Add(wire);
                continue;
            }

            if (!into.TryGetValue(wire.TargetNode, out var list))
                into[wire.TargetNode] = list = [];

            list.Add(wire);
        }

        // By socket, which is a fact about the module, rather than by when the
        // wire happened to be drawn.
        foreach (var list in into.Values)
            list.Sort((first, second) => first.TargetPort.CompareTo(second.TargetPort));

        var finished = new HashSet<Guid>();
        var open = new HashSet<Guid>();

        foreach (var node in Roots(patch))
            Walk(node.Id);

        return backwards;

        // Written as a walk with its own stack rather than as recursion: a patch
        // is a document somebody may have drawn a thousand modules into, and the
        // depth here is the length of the longest chain in it.
        void Walk(Guid from)
        {
            if (!finished.Add(from)) return;

            var stack = new Stack<(Guid Node, int Next)>();

            stack.Push((from, 0));
            open.Add(from);

            while (stack.Count > 0)
            {
                var (node, next) = stack.Pop();
                var wires = into.TryGetValue(node, out var list) ? list : [];

                if (next >= wires.Count)
                {
                    open.Remove(node);
                    continue;
                }

                stack.Push((node, next + 1));

                var wire = wires[next];

                // A wire out of something the walk is still inside is the one
                // that closes the loop. Everything else has either been finished
                // already or is about to be.
                if (open.Contains(wire.SourceNode))
                {
                    backwards.Add(wire);
                    continue;
                }

                if (!finished.Add(wire.SourceNode)) continue;

                open.Add(wire.SourceNode);
                stack.Push((wire.SourceNode, 0));
            }
        }
    }

    /// <summary>
    /// Which of the sockets in <paramref name="written"/> a loop is closed into, each wire taken
    /// in turn: one that comes back to its own module once those before it are drawn, less the
    /// ones already closing a loop. So a loop written with two of them is delayed once.
    /// </summary>
    /// <remarks>
    /// Where a loop is cut decides how many values it keeps: a value held in one module and read
    /// by two is one plane where it is written back, and two where <see cref="Backwards"/> leaves
    /// each reader.
    /// </remarks>
    public static IReadOnlySet<(Guid Node, int Port)> Closing(Patch patch, IReadOnlyList<(Guid Node, int Port)> written)
    {
        var closing = new HashSet<(Guid Node, int Port)>();

        if (written.Count == 0) return closing;

        // Numbers for modules, as a pack is free to write a search this long over and over.
        var numbers = patch.Nodes.Select((node, at) => (node.Id, at)).ToDictionary(pair => pair.Id, pair => pair.at);
        var sources = new List<int>[numbers.Count];
        var late = written.ToHashSet();
        var wires = new Dictionary<(Guid Node, int Port), (int From, int To)>();
        var heard = new int[numbers.Count];
        var (search, searched) = (0, -1);

        foreach (var wire in patch.Connections)
        {
            if (!numbers.TryGetValue(wire.SourceNode, out var from) || !numbers.TryGetValue(wire.TargetNode, out var to)) continue;

            if (late.Contains((wire.TargetNode, wire.TargetPort))) wires[(wire.TargetNode, wire.TargetPort)] = (from, to);
            else (sources[to] ??= []).Add(from);
        }

        foreach (var socket in written)
        {
            if (!wires.Remove(socket, out var wire)) continue;

            if (searched != wire.From) Listen(wire.From);

            if (heard[wire.To] == search)
            {
                closing.Add(socket);
                continue;
            }

            // Not in what was last searched, so that still holds.
            (sources[wire.To] ??= []).Add(wire.From);
        }

        return closing;

        // Marks everything `from` hears, going back along the wires drawn so far.
        void Listen(int from)
        {
            var next = new Stack<int>([from]);

            searched = from;
            heard[from] = ++search;

            while (next.TryPop(out var at))
            {
                foreach (var source in sources[at] ?? [])
                {
                    if (heard[source] == search) continue;

                    heard[source] = search;
                    next.Push(source);
                }
            }
        }
    }

    /// <summary>
    /// The wires of <paramref name="patch"/> the compiler delays: those that close
    /// a loop once its buses are joined, named as they are drawn.
    /// </summary>
    /// <remarks>
    /// Joining a bus moves a wire's source and keeps its target, and an input takes
    /// one wire, so the target socket names the drawn wire a joined one stands for.
    /// </remarks>
    public static IReadOnlySet<Connection> BackwardsThroughBuses(Patch patch)
    {
        var joined = Buses.Joined(patch);

        if (ReferenceEquals(joined, patch)) return Backwards(patch);

        var cut = Backwards(joined).Select(wire => (wire.TargetNode, wire.TargetPort)).ToHashSet();

        return patch.Connections.Where(wire => cut.Contains((wire.TargetNode, wire.TargetPort))).ToHashSet();
    }

    /// <summary>
    /// Where the walk starts: the Output, and then whatever it could not reach.
    /// </summary>
    /// <remarks>
    /// The sink first because that is what a patch is for, and everything a loop
    /// can be heard or seen through hangs off it. The rest by id — an order
    /// nothing about editing can disturb — because a ring nothing reads has no
    /// wire worth preferring, and the only thing that matters there is that the
    /// answer does not wander while somebody is still drawing.
    /// </remarks>
    private static IEnumerable<NodeInstance> Roots(Patch patch) =>
        patch.Nodes
            .Where(node => OutputModule.IsSink(node.TypeId))
            .OrderBy(node => node.Id)
            .Concat(patch.Nodes
                .Where(node => !OutputModule.IsSink(node.TypeId))
                .OrderBy(node => node.Id));

    /// <summary>
    /// Whose the plane on <paramref name="wire"/> is, so that a loop keeps what
    /// it is carrying while the rest of the patch is edited around it.
    /// </summary>
    /// <remarks>
    /// A wire has no id of its own — a <see cref="Connection"/> is the two ends it
    /// joins and nothing else — so the name is made from those ends, the way
    /// <c>Binder</c> makes a module's id out of where in the source it was
    /// written, and cut the same way: SHA-256 to sixteen bytes, because this is a
    /// name and not a secret. Moving either end is therefore a different wire
    /// carrying a different loop, and it begins again from nothing, which is the
    /// honest answer — what it was carrying belonged to a loop that no longer
    /// exists.
    /// </remarks>
    public static Guid Owner(Connection wire)
    {
        ArgumentNullException.ThrowIfNull(wire);

        Span<byte> name = stackalloc byte[40];

        wire.SourceNode.TryWriteBytes(name[..16]);
        wire.TargetNode.TryWriteBytes(name[16..32]);
        BitConverter.TryWriteBytes(name[32..36], wire.SourcePort);
        BitConverter.TryWriteBytes(name[36..], wire.TargetPort);

        Span<byte> hash = stackalloc byte[32];
        System.Security.Cryptography.SHA256.HashData(name, hash);

        return new Guid(hash[..16]);
    }
}
