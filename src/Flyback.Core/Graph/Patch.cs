using System.Text.Json.Serialization;

namespace Flyback.Core.Graph;

/// <summary>The whole document: modules plus the wires between them.</summary>
public sealed class Patch : IWiring
{
    /// <summary>
    /// Which layout of the file this came from, stamped as it is written and
    /// declared first. Null on a patch that has not been through
    /// <c>PatchIO.ToJson</c> and on every file written before the stamp
    /// existed, which is why reading treats null as
    /// <c>PatchIO.FirstVersion</c> rather than as a fault.
    /// </summary>
    public int? Version { get; set; }

    /// <summary>
    /// The plugins this patch cannot be opened without, stamped as it is
    /// written. Null rather than empty where it uses only the engine's own
    /// modules, so an ordinary file looks as it always did.
    /// </summary>
    public List<ModuleProvider>? Requires { get; set; }

    /// <summary>Every module in the patch.</summary>
    public List<NodeInstance> Nodes { get; set; } = [];

    /// <summary>Every wire in the patch.</summary>
    public List<Connection> Connections { get; set; } = [];

    /// <summary>
    /// Which modules are drawn together as one box, and null where none are.
    /// </summary>
    /// <remarks>
    /// The one field here that says nothing about what the patch computes: a
    /// reader that does not know about groups draws every module separately and
    /// is otherwise correct, which is why this could be added without moving
    /// <c>PatchIO.FormatVersion</c>.
    /// </remarks>
    public List<NodeGroup>? Groups { get; set; }

    /// <summary>The knobs on the patch's control panel, in panel order, and null where there are none.</summary>
    public List<PatchControl>? Controls { get; set; }

    /// <summary>
    /// The scale the computer keyboard plays along each row, and null where it is
    /// laid out as a piano.
    /// </summary>
    /// <remarks>
    /// The patch's rather than a MIDI In's, because there is one keyboard and it
    /// can only be laid out one way (ADR-0099). Null rather than a piano written
    /// out, so a patch that never asked for a scale saves as it always did.
    /// </remarks>
    public KeyboardScale? Keyboard { get; set; }

    /// <summary>How long a patch that does not say plays for, in seconds.</summary>
    internal const double DefaultLength = 180;

    private double? length;

    /// <summary>
    /// How long the patch plays for, in seconds to the hundredth, and null for
    /// <see cref="DefaultLength"/>. Held between a tenth of a second and a day.
    /// </summary>
    public double? Length
    {
        get => length;
        set => length = PatchLength.Kept(value);
    }

    /// <summary>How long the patch plays for, said or not.</summary>
    internal double Lasts => length ?? DefaultLength;

    /// <summary>The longest a description may be, in characters.</summary>
    internal const int DescriptionLimit = 400;

    /// <summary>
    /// What the patch is for, in a line of prose, and null where nobody has said.
    /// Set through <see cref="Describe"/>.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Says what the patch is for, or takes the description away with a blank.
    /// </summary>
    /// <remarks>
    /// Held to one line with no straight double quote, because the text language
    /// writes it as a string and a string there has neither: breaks become spaces
    /// and quotes turn typographic.
    /// </remarks>
    internal void Describe(string? to) => Description = Tidied(to);

    /// <summary>What <see cref="Describe"/> would keep of <paramref name="text"/>.</summary>
    internal static string? Tidied(string? text) => Tidied(text, DescriptionLimit);

    /// <summary>The longest an author may be, in characters.</summary>
    internal const int AuthorLimit = 80;

    /// <summary>
    /// Who made the patch, and null where nobody has said. Set through
    /// <see cref="Credit"/>, which holds it to one line as a description is held.
    /// </summary>
    public string? Author { get; set; }

    /// <summary>Says who made the patch, or takes the credit away with a blank.</summary>
    internal void Credit(string? to) => Author = TidiedAuthor(to);

    /// <summary>What <see cref="Credit"/> would keep of <paramref name="author"/>.</summary>
    internal static string? TidiedAuthor(string? author) => Tidied(author, AuthorLimit);

    /// <summary>The longest a tag may be, in characters.</summary>
    internal const int TagLimit = 24;

    /// <summary>The most tags a patch carries.</summary>
    internal const int TagCount = 8;

    /// <summary>
    /// Words to find the patch by, and null where it has none. Set through
    /// <see cref="Tag"/>.
    /// </summary>
    public List<string>? Tags { get; set; }

    /// <summary>Tags the patch with <paramref name="to"/>, or takes its tags away with none.</summary>
    internal void Tag(IEnumerable<string>? to) => Tags = TidiedTags(to);

    /// <summary>
    /// What <see cref="Tag"/> would keep of <paramref name="tags"/>: each one
    /// lower case, with no straight double quote and a hyphen for any run of
    /// spaces, cut to <see cref="TagLimit"/>, and the first <see cref="TagCount"/>
    /// different ones. Null where none is left.
    /// </summary>
    internal static List<string>? TidiedTags(IEnumerable<string>? tags)
    {
        if (tags is null) return null;

        var kept = new List<string>();

        foreach (var tag in tags)
        {
            if (tag is null) continue;

            var words = tag.Replace("\"", "", StringComparison.Ordinal)
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            var tidy = string.Join('-', words).ToLowerInvariant();

            if (tidy.Length > TagLimit) tidy = TextLimit.Clip(tidy, TagLimit).TrimEnd('-');
            if (tidy.Length == 0 || kept.Contains(tidy)) continue;

            kept.Add(tidy);

            if (kept.Count == TagCount) break;
        }

        return kept.Count > 0 ? kept : null;
    }

    private static string? Tidied(string? text, int limit)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var tidy = new System.Text.StringBuilder(text.Length);
        var opening = true;

        foreach (var word in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (tidy.Length > 0) tidy.Append(' ');

            foreach (var c in word)
            {
                if (c != '"')
                {
                    tidy.Append(c);
                    continue;
                }

                tidy.Append(opening ? '“' : '”');
                opening = !opening;
            }
        }

        var kept = tidy.ToString();

        return kept.Length > limit ? TextLimit.Clip(kept, limit).TrimEnd() : kept;
    }

    /// <summary>The module with <paramref name="id"/>, or null where there is none.</summary>
    internal NodeInstance? Find(Guid id) => Nodes.FirstOrDefault(n => n.Id == id);

    NodeInstance? IWiring.Find(Guid id) => Find(id);

    /// <summary>A shallow copy over other modules and wires, sharing everything else with this one.</summary>
    internal Patch With(List<NodeInstance> nodes, List<Connection> connections)
    {
        var copy = (Patch)MemberwiseClone();
        copy.Nodes = nodes;
        copy.Connections = connections;
        return copy;
    }

    /// <summary>The knob called <paramref name="id"/>, or null where the panel has none.</summary>
    internal PatchControl? Control(Guid id) => Controls?.FirstOrDefault(c => c.Id == id);

    /// <summary>The most knobs, switches and buttons a panel holds: as many as MIDI has controller numbers.</summary>
    internal const int MostControls = 128;

    /// <summary>Whether the panel holds as many controls as it may, so another cannot be added.</summary>
    internal bool ControlsFull => (Controls?.Count ?? 0) >= MostControls;

    /// <summary>Puts a new knob at the end of the panel, and hands it back.</summary>
    /// <exception cref="InvalidOperationException">The panel is <see cref="ControlsFull"/>.</exception>
    internal PatchControl AddControl(string? name = null, float value = 0.5f)
    {
        if (ControlsFull) throw new InvalidOperationException($"A panel holds at most {MostControls} controls.");

        var control = new PatchControl { Id = Guid.NewGuid(), Name = name ?? NextControlName(), Value = value };

        (Controls ??= []).Add(control);
        return control;
    }

    /// <summary>
    /// Moves a knob to <paramref name="index"/> on the panel, counted in the order
    /// that holds once it has been taken out of its old place.
    /// </summary>
    /// <returns>Whether it moved.</returns>
    internal bool MoveControl(Guid id, int index)
    {
        if (Control(id) is not { } control) return false;

        var from = Controls!.IndexOf(control);
        var to = Math.Clamp(index, 0, Controls.Count - 1);

        if (from == to) return false;

        Controls.RemoveAt(from);
        Controls.Insert(to, control);
        return true;
    }

    /// <summary>Puts two knobs in each other's places on the panel.</summary>
    internal bool SwapControls(Guid first, Guid second)
    {
        if (first == second || Control(first) is not { } a || Control(second) is not { } b) return false;

        var at = Controls!.IndexOf(a);
        var other = Controls.IndexOf(b);

        Controls[at] = b;
        Controls[other] = a;
        return true;
    }

    /// <summary>
    /// Takes a knob off the panel, leaving every socket that followed it where the
    /// knob had put it.
    /// </summary>
    internal bool RemoveControl(Guid id)
    {
        if (Control(id) is not { } control) return false;

        foreach (var (node, port, _) in ControlMap.Following(this, id).ToList()) ControlMap.LetGo(node, port, control);

        Controls!.Remove(control);
        if (Controls.Count == 0) Controls = null;

        return true;
    }

    /// <summary>"Knob 1", "Knob 2"… — the first number no knob on the panel is using.</summary>
    private string NextControlName()
    {
        var taken = Controls?.Select(c => c.Name).ToHashSet(StringComparer.Ordinal) ?? [];

        for (var n = 1; ; n++)
            if (!taken.Contains($"Knob {n}"))
                return $"Knob {n}";
    }

    /// <summary>The group holding <paramref name="nodeId"/>, or null where none does.</summary>
    internal NodeGroup? GroupOf(Guid nodeId)
    {
        if (Groups is null) return null;

        foreach (var group in Groups)
            if (group.Members.Contains(nodeId))
                return group;

        return null;
    }

    /// <summary>
    /// The group holding <paramref name="nodeId"/> if it is collapsed, which is
    /// the question every drawing and hit-testing decision asks.
    /// </summary>
    internal NodeGroup? CollapsedGroupOf(Guid nodeId) =>
        GroupOf(nodeId) is { Collapsed: true } group ? group : null;

    /// <summary>
    /// Draws <paramref name="members"/> together, and hands back the group. The
    /// sink is left out rather than refused, the way copying leaves it out
    /// (ADR-0045). A module already in a group leaves it, since two boxes both
    /// claiming to draw one module is a picture with no meaning.
    /// </summary>
    /// <returns>
    /// The new group, or null where nothing would be in it: an empty selection
    /// or the sink on its own.
    /// </returns>
    internal NodeGroup? Group(IEnumerable<Guid> members)
    {
        var inside = members
            .Distinct()
            .Where(id => Find(id) is { } node && !OutputModule.IsSink(node.TypeId))
            .ToList();

        if (inside.Count == 0) return null;

        foreach (var id in inside) Forget(id);

        var group = new NodeGroup { Id = Guid.NewGuid(), Members = inside, Collapsed = true };

        // The edge it is born with: whatever is wired across it right now, kept
        // so that unplugging one of those wires leaves the socket behind rather
        // than taking it away. See NodeGroup.Exposed.
        var sockets = SocketsOf(group);

        foreach (var socket in sockets.Inputs) group.Expose(socket);
        foreach (var socket in sockets.Outputs) group.Expose(socket);

        (Groups ??= []).Add(group);
        return group;
    }

    /// <summary>
    /// Puts <paramref name="members"/> into <paramref name="group"/>, taking each out
    /// of any group it was in, and says whether any moved. The sink stays out.
    /// </summary>
    /// <remarks>
    /// The wires they bring across the edge become sockets on it, as a new group's
    /// do; a socket that stood for a wire to one of them is taken off, now the wire
    /// runs inside.
    /// </remarks>
    internal bool Join(NodeGroup group, IEnumerable<Guid> members)
    {
        var arriving = members
            .Distinct()
            .Where(id => !group.Members.Contains(id) && Find(id) is { } node && !OutputModule.IsSink(node.TypeId))
            .ToList();

        if (arriving.Count == 0) return false;

        foreach (var id in arriving) Forget(id);

        group.Members.AddRange(arriving);

        var joining = arriving.ToHashSet();

        var inside = group.Members.ToHashSet();

        group.Exposed.RemoveAll(socket =>
            !joining.Contains(socket.Node)
            && Connections.Any(wire => Across(wire, socket, joining))
            && !Connections.Any(wire => Across(wire, socket, null) && !inside.Contains(Far(wire, socket))));

        ExposeCrossings(group, joining);
        return true;
    }

    /// <summary>
    /// Takes <paramref name="members"/> out of whatever groups hold them, and says
    /// whether any were in one. A group left empty goes.
    /// </summary>
    /// <remarks>The wires they leave behind across an edge become sockets on it.</remarks>
    internal bool Leave(IEnumerable<Guid> members)
    {
        var leaving = members.Where(id => GroupOf(id) is not null).ToHashSet();

        if (leaving.Count == 0) return false;

        var from = leaving.Select(id => GroupOf(id)!).Distinct().ToArray();

        foreach (var id in leaving) Forget(id);

        foreach (var group in from)
            if (Groups?.Contains(group) == true)
                ExposeCrossings(group, leaving);

        return true;
    }

    /// <summary>Whether <paramref name="wire"/> is on <paramref name="socket"/> with its far end among <paramref name="ends"/>, or anywhere when that is null.</summary>
    private static bool Across(Connection wire, GroupSocket socket, IReadOnlySet<Guid>? ends)
    {
        var on = socket.IsOutput
            ? wire.SourceNode == socket.Node && wire.SourcePort == socket.Port
            : wire.TargetNode == socket.Node && wire.TargetPort == socket.Port;

        return on && (ends is null || ends.Contains(Far(wire, socket)));
    }

    /// <summary>The module at the other end of a wire on <paramref name="socket"/>.</summary>
    private static Guid Far(Connection wire, GroupSocket socket) => socket.IsOutput ? wire.TargetNode : wire.SourceNode;

    /// <summary>Puts on <paramref name="group"/>'s edge every socket a wire crossing it has, where one end is among <paramref name="moved"/>.</summary>
    private void ExposeCrossings(NodeGroup group, IReadOnlySet<Guid> moved)
    {
        var inside = group.Members.ToHashSet();

        foreach (var wire in Connections)
        {
            if (!moved.Contains(wire.SourceNode) && !moved.Contains(wire.TargetNode)) continue;

            var from = inside.Contains(wire.SourceNode);
            var to = inside.Contains(wire.TargetNode);

            if (from == to) continue;

            group.Expose(to
                ? new GroupSocket(wire.TargetNode, wire.TargetPort, IsOutput: false)
                : new GroupSocket(wire.SourceNode, wire.SourcePort, IsOutput: true));
        }
    }

    /// <summary>Stops drawing a group, without touching anything inside it.</summary>
    internal bool Ungroup(Guid groupId)
    {
        if (Groups is null) return false;

        var went = Groups.RemoveAll(g => g.Id == groupId) > 0;

        if (Groups.Count == 0) Groups = null;

        return went;
    }

    /// <summary>
    /// Takes a module out of whatever group holds it, dropping any group left empty.
    /// </summary>
    private void Forget(Guid nodeId)
    {
        if (Groups is null) return;

        foreach (var group in Groups)
        {
            group.Members.Remove(nodeId);

            // And the sockets that were pointing at it. A socket names a module,
            // so one whose module has left the box is a socket onto nothing —
            // SocketsOf would decline to draw it either way, and leaving it here
            // would be leaving it to come back if the module ever rejoined.
            group.Exposed.RemoveAll(s => s.Node == nodeId);
        }

        Groups.RemoveAll(g => g.Members.Count == 0);

        if (Groups.Count == 0) Groups = null;
    }

    /// <summary>
    /// Every port of <paramref name="group"/> at which a wire crosses its
    /// boundary — see <see cref="GroupSockets"/> for what is and is not one.
    /// </summary>
    /// <remarks>
    /// A wire crossing now and <see cref="NodeGroup.Exposed"/> each put a socket
    /// there: the first is why a box round a wired chain arrives with an edge on
    /// it, the second why taking a wire off leaves the socket. Ordered down the
    /// canvas and then across it, and free to change on the next edit, since a
    /// row's position is never written down.
    /// </remarks>
    internal GroupSockets SocketsOf(NodeGroup group)
    {
        var inside = group.Members.ToHashSet();

        var arriving = new List<GroupSocket>();
        var leaving = new List<GroupSocket>();

        foreach (var wire in Connections)
        {
            var from = inside.Contains(wire.SourceNode);
            var to = inside.Contains(wire.TargetNode);

            // Both ends inside is a wire the box hides; both ends outside is a
            // wire it has nothing to do with. Only one of each is a crossing.
            if (from == to) continue;

            if (to)
            {
                var socket = new GroupSocket(wire.TargetNode, wire.TargetPort, IsOutput: false);
                if (!arriving.Contains(socket)) arriving.Add(socket);
            }
            else
            {
                var socket = new GroupSocket(wire.SourceNode, wire.SourcePort, IsOutput: true);
                if (!leaving.Contains(socket)) leaving.Add(socket);
            }
        }

        foreach (var socket in group.Exposed)
        {
            // Dropped rather than drawn where it names a module that has left the
            // group or gone from the patch, or a port that module no longer has —
            // a socket onto nothing is worse than a socket that is missing.
            if (!inside.Contains(socket.Node)) continue;
            if (Find(socket.Node) is not { } node) continue;
            if (NodeCatalog.Get(node.TypeId) is not { } def) continue;

            var side = socket.IsOutput ? leaving : arriving;
            var ports = socket.IsOutput ? def.Outputs : def.Inputs;

            if (socket.Port < ports.Count && !side.Contains(socket)) side.Add(socket);
        }

        arriving.Sort(Down);
        leaving.Sort(Down);

        return new GroupSockets(arriving, leaving);
    }

    /// <summary>
    /// Whether a wire is on this socket right now, which decides whether it can
    /// be taken off the edge — one that is wired comes straight back.
    /// </summary>
    internal bool Wired(NodeGroup group, GroupSocket socket)
    {
        var inside = group.Members.ToHashSet();

        foreach (var wire in Connections)
        {
            if (socket.IsOutput)
            {
                if (wire.SourceNode == socket.Node
                    && wire.SourcePort == socket.Port
                    && !inside.Contains(wire.TargetNode))
                    return true;
            }
            else if (wire.TargetNode == socket.Node
                && wire.TargetPort == socket.Port
                && !inside.Contains(wire.SourceNode))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether <paramref name="socket"/> can be put on <paramref name="group"/>'s
    /// edge: a port of a module inside, with no wire on it, not there already.
    /// </summary>
    internal bool Exposable(NodeGroup group, GroupSocket socket)
    {
        if (!group.Members.Contains(socket.Node) || group.Exposed.Contains(socket)) return false;
        if (Find(socket.Node) is not { } node || NodeCatalog.Get(node.TypeId) is not { } def) return false;
        if (socket.Port < 0 || socket.Port >= (socket.IsOutput ? def.Outputs : def.Inputs).Count) return false;

        return socket.IsOutput
            ? !Connections.Any(c => c.SourceNode == socket.Node && c.SourcePort == socket.Port)
            : IncomingTo(socket.Node, socket.Port) is null;
    }

    /// <summary>Down the canvas, then across it, then by port.</summary>
    private int Down(GroupSocket a, GroupSocket b)
    {
        var first = Find(a.Node);
        var second = Find(b.Node);

        if (first is null || second is null) return 0;

        var vertical = first.Y.CompareTo(second.Y);
        if (vertical != 0) return vertical;

        var horizontal = first.X.CompareTo(second.X);
        if (horizontal != 0) return horizontal;

        return a.Port.CompareTo(b.Port);
    }

    /// <summary>The first module of a type, or null where the patch has none.</summary>
    internal NodeInstance? FirstOf(string typeId) => Nodes.FirstOrDefault(n => n.TypeId == typeId);

    /// <summary>
    /// The Output. Every patch has exactly one — <see cref="EnsureOutput"/> puts
    /// it there and <see cref="Remove"/> will not take it away. Ignored by the
    /// serialiser, which would otherwise write a second copy of a node already
    /// in <see cref="Nodes"/>.
    /// </summary>
    [JsonIgnore]
    internal NodeInstance Output =>
        FirstOf(OutputModule.TypeId)
        ?? throw new InvalidOperationException("This patch has no Output. Call EnsureOutput after building it by hand.");

    /// <summary>
    /// Whether another module of this type may be placed. Everything says yes
    /// but the Output, of which a patch has exactly one, always, and the Song,
    /// of which it has at most one.
    /// </summary>
    /// <remarks>
    /// Compilation roots at the Output it finds and walks backwards (ADR-0011),
    /// so a second is never reached: whatever is wired into it looks connected,
    /// renders nothing, and raises no complaint, because the patch compiled.
    /// </remarks>
    internal bool CanAdd(string typeId) =>
        !OutputModule.IsSink(typeId) && (typeId != SongModule.TypeId || Nodes.All(node => node.TypeId != typeId));

    /// <summary>
    /// Puts the Output in place if it is not already there, and hands it back.
    /// Called on every patch that enters the program — built, loaded or
    /// assembled by a plugin — so nothing downstream has to cope with a patch
    /// that has no sink. Making it unremovable is what lets the shell hang every
    /// audio and video setting off it (ADR-0037).
    /// </summary>
    /// <param name="id">What to call one that has to be made — see <see cref="NodeInstance.Create"/>.</param>
    /// <param name="modules"></param>
    internal NodeInstance EnsureOutput(ModuleCatalog? modules = null, Guid? id = null)
    {
        if (FirstOf(OutputModule.TypeId) is { } existing) return existing;

        var catalog = modules ?? NodeCatalog.Current;
        var node = NodeInstance.Create(catalog.Require(OutputModule.TypeId), OutputX, OutputY, id);

        Nodes.Add(node);
        return node;
    }

    /// <summary>
    /// Where a freshly made Output lands. To the right of center, because the
    /// editor frames the whole patch and a sink is what everything else points at.
    /// </summary>
    private const double OutputX = 1100;
    private const double OutputY = 320;

    /// <summary>The wire feeding an input, if any. An input takes at most one.</summary>
    internal Connection? IncomingTo(Guid node, int port) =>
        Connections.FirstOrDefault(c => c.TargetNode == node && c.TargetPort == port);

    Connection? IWiring.IncomingTo(Guid node, int port) => IncomingTo(node, port);

    /// <summary>
    /// Which halves of the Output have anything wired into them: whether there
    /// is a picture to see, and whether there is a sound to hear.
    /// </summary>
    /// <remarks>
    /// Both compile whatever the answer — an unwired sink is a flat color and
    /// silence. This is the question before that: whether writing a file of
    /// either would be writing anything at all.
    /// </remarks>
    internal (bool Picture, bool Sound) Reaches()
    {
        if (FirstOf(OutputModule.TypeId) is not { } sink) return (false, false);

        return (
            IncomingTo(sink.Id, OutputModule.ColorPort) is not null,
            IncomingTo(sink.Id, OutputModule.LeftPort) is not null
            || IncomingTo(sink.Id, OutputModule.RightPort) is not null);
    }

    /// <summary>
    /// Wires two sockets together, replacing whatever already fed the target
    /// input. Outputs may fan out to any number of inputs.
    /// </summary>
    /// <remarks>
    /// A module may be wired to itself: that is a loop of one, and the wire
    /// closing it carries the evaluation before like the wire closing any other
    /// (ADR-0075). It was refused while a cycle was an error, which is what it
    /// was the shortest example of.
    /// </remarks>
    internal void Connect(Guid sourceNode, int sourcePort, Guid targetNode, int targetPort)
    {
        // Already there. Taken off and put on the end it would be the same patch
        // in a different order, which a snapshot cannot tell from an edit.
        if (Connections.Contains(new Connection(sourceNode, sourcePort, targetNode, targetPort))) return;

        Connections.RemoveAll(c => c.TargetNode == targetNode && c.TargetPort == targetPort);
        ConnectFree(new Connection(sourceNode, sourcePort, targetNode, targetPort));
    }

    /// <summary>Draws a wire into an input known to have none, without looking for one.</summary>
    internal void ConnectFree(Connection wire)
    {
        Connections.Add(wire);

        // A wire drawn across a box's edge puts a socket there for good. Here
        // rather than at the canvas, so it holds for a wire made by an assistant
        // or a preset too — and deliberately not in Disconnect: taking the wire
        // off leaves the socket. See NodeGroup.Exposed.
        Cross(wire.SourceNode, wire.SourcePort, wire.TargetNode, wire.TargetPort);
    }

    /// <summary>
    /// Puts a socket on the edge of whichever box a new wire crosses, at each end
    /// of it that a box has an edge at.
    /// </summary>
    private void Cross(Guid sourceNode, int sourcePort, Guid targetNode, int targetPort)
    {
        if (Groups is null) return;

        var from = GroupOf(sourceNode);
        var to = GroupOf(targetNode);

        // A wire inside one box crosses nothing, so it puts no socket anywhere.
        if (ReferenceEquals(from, to)) return;

        from?.Expose(new GroupSocket(sourceNode, sourcePort, IsOutput: true));
        to?.Expose(new GroupSocket(targetNode, targetPort, IsOutput: false));
    }

    /// <summary>
    /// Removes the wire into socket <paramref name="targetPort"/> of module <paramref
    /// name="targetNode"/>, if there is one.
    /// </summary>
    internal void Disconnect(Guid targetNode, int targetPort) =>
        Connections.RemoveAll(c => c.TargetNode == targetNode && c.TargetPort == targetPort);

    /// <summary>
    /// Takes a module out, along with every wire touching it. The Output is
    /// refused: a patch cannot be without it.
    /// </summary>
    /// <returns>Whether anything was removed.</returns>
    internal bool Remove(Guid nodeId)
    {
        if (Find(nodeId) is { } node && OutputModule.IsSink(node.TypeId)) return false;

        var removed = Nodes.RemoveAll(n => n.Id == nodeId) > 0;
        Connections.RemoveAll(c => c.SourceNode == nodeId || c.TargetNode == nodeId);

        // A box may not go on claiming to draw a module that is not there any
        // more, and one emptied by this stops existing — see Forget.
        if (removed) Forget(nodeId);

        return removed;
    }

    /// <summary>The same for many modules at once, none of them an Output.</summary>
    internal void RemoveMany(IReadOnlySet<Guid> gone)
    {
        if (gone.Count == 0) return;

        Nodes.RemoveAll(n => gone.Contains(n.Id));
        Connections.RemoveAll(c => gone.Contains(c.SourceNode) || gone.Contains(c.TargetNode));

        foreach (var id in gone) Forget(id);
    }
}
