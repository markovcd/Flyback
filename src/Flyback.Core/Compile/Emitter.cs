namespace Flyback.Core.Compile;

/// <summary>
/// Builds the flat op list for a patch. Every value gets a freshly allocated
/// register, so the program is in SSA form and no op ever aliases its inputs.
/// </summary>
public sealed class Emitter
{
    /// <summary>Made by the compiler; a module is handed one to emit into.</summary>
    internal Emitter() { }

    private readonly List<Op> ops = [];
    private readonly Dictionary<float, Slot> constants = [];
    private readonly Dictionary<OpCode, Slot> loads = [];

    /// <summary>The register each live input was read into, so it is read once.</summary>
    private readonly Dictionary<string, Slot> lives = [];

    /// <summary>The clips this program reads, one entry per distinct one.</summary>
    private readonly List<LoadedSample> tables = [];

    /// <summary>The pictures this program reads, one entry per distinct one.</summary>
    private readonly List<LoadedImage> pictures = [];

    /// <summary>
    /// The live inputs this program reads, one entry per distinct one — see
    /// <see cref="Live"/>.
    /// </summary>
    private readonly List<string> liveInputs = [];

    /// <summary>
    /// The (x, y, t) that <see cref="Load"/> hands back in place of the pixel's
    /// own, while something is being read over a domain the patch supplies.
    /// </summary>
    private readonly Stack<(Slot X, Slot Y, Slot T)> domains = new();

    /// <summary>
    /// The two cells every stateful module wants and none of them owns — see
    /// <see cref="Interval"/> and <see cref="HasMemory"/>. Held here, so a patch
    /// with four filters in it costs two cells and not eight.
    /// </summary>
    private Slot? interval;
    private Slot? memory;

    /// <summary>
    /// Which node owns each cell of memory this program asks for, in the order
    /// it asks — see <see cref="StateOwners"/> for what it buys.
    /// </summary>
    private readonly List<Guid> delayOwners = [];
    private readonly List<Guid> phaseOwners = [];
    private readonly List<Guid> unitOwners = [];
    private readonly List<Guid> planeOwners = [];

    /// <summary>
    /// Whose ops are being emitted, which the caller sets around each module's
    /// emit function.
    /// </summary>
    /// <remarks>
    /// Here rather than passed to the helpers that claim a cell, because a module
    /// claims one from inside its own emit function and has no idea it is being
    /// compiled. Saved and restored rather than set: a swept input resolves other
    /// modules during this one's emit, so a field only ever assigned would
    /// attribute the inner module's oscillators to the outer one.
    /// </remarks>
    internal Guid Owner { get; set; }

    /// <summary>Who owns what, as this program has it so far.</summary>
    internal StateOwners Owners => new(
        [.. delayOwners],
        [.. phaseOwners],
        [.. unitOwners],
        [.. planeOwners]);

    /// <summary>How long the patch plays for, in seconds, as Time's length reads it.</summary>
    internal double Length { get; init; } = Graph.Patch.DefaultLength;

    internal int RegisterCount { get; private set; }

    /// <summary>
    /// How many one-evaluation cells have been handed out. Unlike a register
    /// these are not SSA — a cell is read and then written — so they are counted
    /// separately and by hand.
    /// </summary>
    internal int UnitSlotCount { get; private set; }

    /// <summary>Claims a cell for one cycle in the patch to carry a value round.</summary>
    public int AllocateUnitSlot() => AllocateUnitSlot(Owner);

    /// <summary>
    /// The same, for a cell that belongs to somebody other than whoever is being
    /// emitted — which is only ever the two the compiler shares.
    /// </summary>
    private int AllocateUnitSlot(Guid owner)
    {
        unitOwners.Add(owner);

        return UnitSlotCount++;
    }

    /// <summary>
    /// How many planes the program needs — a cell per pixel each, so this is the
    /// one count a renderer pays for in megabytes rather than in words.
    /// </summary>
    internal int PlaneSlotCount { get; private set; }

    /// <summary>
    /// Claims a plane: a cell the screen can keep as well as the speakers, which
    /// is a number per pixel where <see cref="AllocateUnitSlot()"/> is one number.
    /// </summary>
    /// <remarks>
    /// Asked for rather than given, because most cells do not want one. A filter
    /// keeping its integrators in cells answers for a picture the way
    /// <see cref="HasMemory"/> lets it — a lowpass at DC, which is what a single
    /// evaluation with nothing before it is — and were its cells planes it would
    /// quietly become a filter over frames instead, in every patch that has one.
    /// </remarks>
    public int AllocatePlaneSlot()
    {
        planeOwners.Add(Owner);

        return PlaneSlotCount++;
    }

    /// <summary>Every op as emitted, unpruned. Only tests call it, to run hand-built ops through the interpreter; compiling uses <see cref="ToProgram(Slot, bool)"/>.</summary>
    internal Op[] ToProgram() => [.. ops];

    /// <summary>
    /// The program without the ops nothing reads: what <paramref name="result"/>
    /// is worked out from, and what the program remembers or hands outside.
    /// </summary>
    /// <remarks>
    /// The graph walk already leaves out every module the sink cannot reach, and
    /// this is the same rule one level down. A module is emitted whole, since its
    /// emit function cannot know which of its outputs are wired — so a Noise read
    /// only for its hiss would otherwise run thirteen rows of pink on every
    /// sample. A loop is the one thing read against the order of the program: what
    /// a plane is handed counts only where the plane is read by something that does.
    /// <para>
    /// Registers keep their numbers, which leaves holes in the bank and leaves
    /// every slot a caller is holding meaning what it meant. Planes are numbered
    /// afresh, since a renderer holds one for each, at every pixel.
    /// </para>
    /// </remarks>
    /// <param name="result">What the program is for.</param>
    /// <param name="remembers">
    /// Whether the program is run with cells behind it, as the speakers' is. The
    /// picture's is not, so there an op that fills a cell does nothing, and neither
    /// does what <see cref="HasMemory"/> turns off.
    /// </param>
    internal Op[] ToProgram(Slot result, bool remembers = true) => ToProgram(result, remembers, out _);

    /// <summary>The same, and who owns what the program left keeps.</summary>
    internal Op[] ToProgram(Slot result, bool remembers, out StateOwners owners)
    {
        var all = remembers ? ops : Forgetful(ops);
        var made = new int[RegisterCount];
        var kept = new bool[all.Count];
        var next = new Stack<int>();

        Array.Fill(made, -1);

        for (var at = 0; at < all.Count; at++)
            for (var w = 0; w < OpShape.Outputs(all[at].Code); w++)
                made[all[at].Out + w] = at;

        var fills = Enumerable.Range(0, all.Count)
            .Where(at => all[at].Code == OpCode.PlaneWrite)
            .ToLookup(at => (int)all[at].K);

        for (var i = 0; i < result.Width; i++) Keep(made[result.Base + i]);

        for (var at = 0; at < all.Count; at++)
            if (OpShape.Kept(all[at].Code) && all[at].Code != OpCode.PlaneWrite) Keep(at);

        while (next.TryPop(out var at))
        {
            foreach (var register in OpShape.Reads(all[at])) Keep(made[register]);

            if (all[at].Code == OpCode.PlaneRead)
                foreach (var fill in fills[(int)all[at].K]) Keep(fill);
        }

        return Renumbered([.. all.Where((_, at) => kept[at])], out owners);

        void Keep(int at)
        {
            if (at < 0 || kept[at]) return;

            kept[at] = true;
            next.Push(at);
        }
    }

    /// <summary>
    /// The ops as they come out where every cell reads nought: what is multiplied by
    /// one is nought, a mix it settles is its first side, and filling one is nothing.
    /// </summary>
    private static List<Op> Forgetful(IReadOnlyList<Op> ops)
    {
        var nought = new HashSet<int>();
        var left = new List<Op>(ops.Count);

        foreach (var op in ops)
        {
            switch (op.Code)
            {
                case OpCode.UnitWrite or OpCode.ClockWrite:
                    continue;

                case OpCode.UnitRead:
                case OpCode.Copy when nought.Contains(op.A):
                    nought.Add(op.Out);
                    left.Add(op);
                    break;

                case OpCode.Mul when nought.Contains(op.A) || nought.Contains(op.B):
                    nought.Add(op.Out);
                    left.Add(new Op(OpCode.Copy, op.Out, nought.Contains(op.A) ? op.A : op.B));
                    break;

                case OpCode.Mix when nought.Contains(op.C):
                    if (nought.Contains(op.A)) nought.Add(op.Out);
                    left.Add(new Op(OpCode.Copy, op.Out, op.A));
                    break;

                default:
                    left.Add(op);
                    break;
            }
        }

        return left;
    }

    /// <summary>The program with its planes counted from nought, and their owners with them.</summary>
    private Op[] Renumbered(Op[] program, out StateOwners owners)
    {
        var planes = program
            .Where(op => op.Code is OpCode.PlaneRead or OpCode.PlaneWrite)
            .Select(op => (int)op.K)
            .Distinct()
            .Order()
            .ToList();

        owners = Owners with { Planes = [.. planes.Select(plane => planeOwners[plane])] };

        return [.. program.Select(op => op.Code is OpCode.PlaneRead or OpCode.PlaneWrite
            ? new Op(op.Code, op.Out, op.A, op.B, op.C, planes.BinarySearch((int)op.K))
            : op)];
    }

    private int Allocate(int count)
    {
        var first = RegisterCount;
        RegisterCount += count;
        return first;
    }

    private void Add(Op op) => ops.Add(op);

    /// <summary>A scalar literal. Repeated values share a register.</summary>
    public Slot Constant(float value)
    {
        if (constants.TryGetValue(value, out var existing)) return existing;

        var slot = Slot.Scalar(Allocate(1));
        Add(new Op(OpCode.Const, slot.Base, k: value));
        constants[value] = slot;
        return slot;
    }

    /// <summary>
    /// Reads what follows over a domain the patch supplies rather than the one
    /// the renderer does: every Coordinates and every Time resolved before the
    /// matching <see cref="PopDomain"/> is handed these three registers.
    /// </summary>
    /// <remarks>
    /// This is how a Probe charts a signal. In a program with one (x, y, t) per
    /// evaluation, substituting the three where the subtree reads them is the only
    /// way to say "the signal at a moment that varies along the picture", and what
    /// comes back are ordinary registers, so neither backend can tell. A stack
    /// rather than three fields, because a Probe may be read from inside another
    /// one's sweep.
    /// </remarks>
    public void PushDomain(Slot x, Slot y, Slot t) => domains.Push((x, y, t));

    /// <summary>Puts back the domain that was in force before the matching push.</summary>
    public void PopDomain() => domains.Pop();

    /// <summary>Which of x, y and t were read since this was last cleared, as <see cref="DomainRead"/> bits.</summary>
    private int reads;

    /// <summary>What <see cref="Once"/> has lowered, by module and key.</summary>
    private readonly Dictionary<(Guid Owner, string Key), List<(Slot[] Inputs, DomainRead Read, Slot[] Outputs)>> onces = [];

    /// <summary>
    /// Lowers part of a module once however many times the module is lowered,
    /// wherever <paramref name="inputs"/> and the x, y and t it read come out the same.
    /// </summary>
    /// <remarks>
    /// A module read by a sweep is lowered once per place, and most of one seldom
    /// depends on the place: a struck plate rings the same wherever it is looked at.
    /// What <paramref name="lower"/> reads of the domain is noticed; every other slot
    /// it reads and did not make must be in <paramref name="inputs"/>. State it
    /// claims is claimed once too, so two readings of one plate are one plate.
    /// </remarks>
    public Slot[] Once(string key, Slot[] inputs, Func<Slot[]> lower)
    {
        if (!onces.TryGetValue((Owner, key), out var earlier)) onces[(Owner, key)] = earlier = [];

        foreach (var (had, read, outputs) in earlier)
        {
            if (!had.AsSpan().SequenceEqual(inputs) || !Rereads(read)) continue;

            reads |= read.Mask;
            return outputs;
        }

        var (lowered, measured) = Reading(lower);

        earlier.Add(([.. inputs], measured, lowered));
        return lowered;
    }

    /// <summary>Runs <paramref name="lower"/> and says which of the domain's registers it read.</summary>
    internal (T Value, DomainRead Read) Reading<T>(Func<T> lower)
    {
        var outer = reads;
        reads = 0;

        try
        {
            var value = lower();

            return (value, new DomainRead(
                reads,
                (reads & DomainRead.ReadsX) != 0 ? Current(OpCode.LoadX) : default,
                (reads & DomainRead.ReadsY) != 0 ? Current(OpCode.LoadY) : default,
                (reads & DomainRead.ReadsT) != 0 ? Current(OpCode.LoadT) : default));
        }
        finally
        {
            reads |= outer;
        }
    }

    /// <summary>
    /// Whether lowering again now would read the registers <paramref name="read"/>
    /// did, so what it made then serves now; and if so, counts them as read here.
    /// </summary>
    internal bool Reuses(DomainRead read)
    {
        if (!Rereads(read)) return false;

        reads |= read.Mask;
        return true;
    }

    private bool Rereads(DomainRead read) =>
        ((read.Mask & DomainRead.ReadsX) == 0 || Current(OpCode.LoadX) == read.X)
        && ((read.Mask & DomainRead.ReadsY) == 0 || Current(OpCode.LoadY) == read.Y)
        && ((read.Mask & DomainRead.ReadsT) == 0 || Current(OpCode.LoadT) == read.T);

    /// <summary>The register <see cref="Load"/> would hand back, without emitting one that is not there yet.</summary>
    private Slot Current(OpCode code)
    {
        if (domains.Count > 0)
        {
            var (x, y, t) = domains.Peek();

            return code switch { OpCode.LoadX => x, OpCode.LoadY => y, _ => t };
        }

        return loads.GetValueOrDefault(code);
    }

    /// <summary>A per-pixel input (x, y or time). Emitted once and reused.</summary>
    public Slot Load(OpCode code)
    {
        reads |= code switch
        {
            OpCode.LoadX => DomainRead.ReadsX,
            OpCode.LoadY => DomainRead.ReadsY,
            OpCode.LoadT => DomainRead.ReadsT,
            _ => 0,
        };

        // A substituted domain neither reads the cache nor writes to it: these
        // registers belong to the sweep that pushed them, and the next sweep
        // will want different ones. Only the renderer's own x, y and t are
        // emitted once and shared by everything that asks for them.
        if (domains.Count > 0)
        {
            var (x, y, t) = domains.Peek();

            switch (code)
            {
                case OpCode.LoadX: return x;
                case OpCode.LoadY: return y;
                case OpCode.LoadT: return t;
            }
        }

        return Renderers(code);
    }

    /// <summary>The renderer's own input, whatever domain a sweep has pushed over it.</summary>
    private Slot Renderers(OpCode code)
    {
        if (loads.TryGetValue(code, out var existing)) return existing;

        var slot = Slot.Scalar(Allocate(1));
        Add(new Op(code, slot.Base));
        loads[code] = slot;
        return slot;
    }

    /// <summary>
    /// How far the renderer's clock moved since the previous evaluation, in
    /// seconds — the sample rate, said the other way round.
    /// </summary>
    /// <remarks>
    /// Nothing tells a module what rate it runs at, and this is how one finds
    /// out: a cell holds the clock as it was, and the difference is the interval.
    /// It is what lets a filter turn a cutoff in hertz into a coefficient without
    /// the engine handing it anything. Emitted once and shared, because it is a
    /// property of the evaluation rather than of the module asking — a pushed
    /// domain does not change it either, since a Probe sweeping time is drawing
    /// against the renderer's clock. Zero on the first evaluation, and
    /// meaningless where the program has no state — see
    /// <see cref="HasMemory"/>.
    /// </remarks>
    public Slot Interval()
    {
        if (interval is { } existing) return existing;

        var now = Renderers(OpCode.LoadT);

        // Nobody's, because it is everybody's. A cell attributed to whichever
        // module happened to ask first would be dropped when that module was
        // deleted, and the interval it measures would read as a jump on the
        // evaluation after.
        var cell = AllocateUnitSlot(StateOwners.Shared);
        var moved = Binary(OpCode.Sub, now, UnitRead(cell));

        // Written as a clock rather than as a signal, which is the difference
        // between a cell that is bounded to the rails and one that is not. What
        // goes in here is the time itself, and the time passes sixteen after
        // sixteen seconds — see OpCode.ClockWrite.
        ClockWrite(cell, now);

        return (interval = moved).Value;
    }

    /// <summary>
    /// One where the program has a memory behind it, zero where it has none.
    /// </summary>
    /// <remarks>
    /// A cell written one and read back as one from the second evaluation on, and
    /// read as zero for ever on the video path, where a write goes nowhere. It is
    /// the only way a module can ask at all: an emit function runs at compile
    /// time, long before anything knows which sink will run the program. Mixing
    /// on it gives a picture a decided answer (ADR-0041) rather than whatever the
    /// arithmetic falls out at. Shared like <see cref="Interval"/>.
    /// </remarks>
    public Slot HasMemory()
    {
        if (memory is { } existing) return existing;

        var cell = AllocateUnitSlot(StateOwners.Shared);
        var live = UnitRead(cell);

        UnitWrite(cell, Constant(1f));

        return (memory = live).Value;
    }

    /// <summary>
    /// Emits <paramref name="code"/> on each component of <paramref name="a"/> and returns the
    /// result, as wide as <paramref name="a"/>.
    /// </summary>
    public Slot Unary(OpCode code, Slot a)
    {
        var first = Allocate(a.Width);
        for (var i = 0; i < a.Width; i++)
            Add(new Op(code, first + i, a.Component(i)));
        return new Slot(first, a.Width);
    }

    /// <summary>
    /// Emits <paramref name="code"/> on each component of <paramref name="a"/> and <paramref
    /// name="b"/>, the narrower broadcast, and returns the result, as wide as the wider.
    /// </summary>
    public Slot Binary(OpCode code, Slot a, Slot b)
    {
        var width = Math.Max(a.Width, b.Width);
        var first = Allocate(width);
        for (var i = 0; i < width; i++)
            Add(new Op(code, first + i, a.Component(i), b.Component(i)));
        return new Slot(first, width);
    }

    /// <summary>
    /// Emits <paramref name="code"/> on each component of its three operands, the narrower ones
    /// broadcast, and returns the result, as wide as the widest.
    /// </summary>
    public Slot Ternary(OpCode code, Slot a, Slot b, Slot c)
    {
        var width = Math.Max(a.Width, Math.Max(b.Width, c.Width));
        var first = Allocate(width);
        for (var i = 0; i < width; i++)
            Add(new Op(code, first + i, a.Component(i), b.Component(i), c.Component(i)));
        return new Slot(first, width);
    }

    /// <summary>
    /// An op that owns a delay line. Scalar only, whatever arrives: a color would
    /// need three buffers, and <see cref="OpCode.SampleFeedback"/> already does
    /// what a delayed picture would mean.
    /// </summary>
    /// <param name="position"></param>
    /// <param name="clip"></param>
    /// <summary>
    /// Reads a loaded clip at a position in seconds. Two modules given the same
    /// clip share one table, the way two given the same number share one literal.
    /// </summary>
    public Slot Table(Slot position, LoadedSample clip)
    {
        var index = tables.IndexOf(clip);

        if (index < 0)
        {
            index = tables.Count;
            tables.Add(clip);
        }

        var first = Allocate(1);
        Add(new Op(OpCode.Table, first, position.Component(0), k: index));

        return Slot.Scalar(first);
    }

    /// <summary>The clips this program reads, in the order their ops name them.</summary>
    internal IReadOnlyList<LoadedSample> Tables => tables;

    /// <summary>
    /// Reads a loaded picture at a place. Two modules given the same picture
    /// share one texture, which is what stops a patch showing one file four times
    /// from uploading it four times.
    /// </summary>
    public Slot Picture(Slot x, Slot y, LoadedImage image)
    {
        var index = pictures.IndexOf(image);

        if (index < 0)
        {
            index = pictures.Count;
            pictures.Add(image);
        }

        var first = Allocate(3);
        Add(new Op(OpCode.SamplePicture, first, x.Component(0), y.Component(0), k: index));

        return Slot.Color(first);
    }

    /// <summary>The pictures this program reads, in the order their ops name them.</summary>
    internal IReadOnlyList<LoadedImage> Pictures => pictures;

    /// <summary>
    /// Reads whatever is being played into <paramref name="key"/> right now — a
    /// value from outside the patch, which may differ on the next evaluation.
    /// </summary>
    /// <remarks>
    /// Two modules asking for the same key share one register, which is not
    /// merely a saving: two MIDI modules reading one keyboard have to agree about
    /// what it is doing, and sharing the register is how they cannot fail to. One
    /// evaluation is one moment, and a key that was down for half of it was not
    /// down twice.
    /// </remarks>
    internal Slot Live(string key)
    {
        var index = liveInputs.IndexOf(key);

        if (index < 0)
        {
            index = liveInputs.Count;
            liveInputs.Add(key);
        }

        if (lives.TryGetValue(key, out var existing)) return existing;

        var slot = Slot.Scalar(Allocate(1));
        Add(new Op(OpCode.LoadLive, slot.Base, k: index));

        return lives[key] = slot;
    }

    /// <summary>What this program is played with, in the order its ops name them.</summary>
    internal IReadOnlyList<string> LiveInputs => liveInputs;

    /// <summary>
    /// Keeps <paramref name="value"/> where something outside the program can
    /// look at it, and returns nothing because there is nothing to return.
    /// </summary>
    /// <param name="scope">
    /// Which trace, counted the same way in both of a patch's programs so the one
    /// writing and the one drawing agree about which is which.
    /// </param>
    /// <param name="value"></param>
    internal void Tap(int scope, Slot value) =>
        Add(new Op(OpCode.Tap, -1, value.Component(0), k: scope));

    /// <summary>
    /// Emits a delay-line op (<see cref="OpCode.Delay"/> or <see cref="OpCode.Allpass"/>) and
    /// returns its scalar output.
    /// <paramref name="gain"/> is the feedback, <paramref name="time"/> the delay in seconds
    /// and <paramref name="maximum"/> the longest delay it will be asked for, in seconds, which
    /// sizes the buffer.
    /// </summary>
    public Slot DelayLine(OpCode code, Slot input, Slot gain, Slot time, float maximum)
    {
        var first = Allocate(1);
        delayOwners.Add(Owner);
        Add(new Op(code, first, input.Component(0), gain.Component(0), time.Component(0), maximum));
        return Slot.Scalar(first);
    }

    /// <summary>
    /// A phase accumulator, carrying its running total from one evaluation to the
    /// next. Scalar only, like the delay lines: a color has no phase.
    /// </summary>
    /// <param name="input">
    /// The domain the oscillator runs over — Time, usually, but anything at all.
    /// Only how far it moves is used, which is what lets a patch drive an
    /// oscillator with a signal rather than a clock.
    /// </param>
    /// <param name="frequency">Cycles per unit of <paramref name="input"/>.</param>
    /// <param name="offset">
    /// Added after the accumulation rather than into it, so a phase input stays
    /// the direct offset it reads as.
    /// </param>
    public Slot Phase(Slot input, Slot frequency, Slot offset)
    {
        var first = Allocate(1);
        phaseOwners.Add(Owner);
        Add(new Op(
            OpCode.Phase,
            first,
            input.Component(0),
            frequency.Component(0),
            offset.Component(0)));
        return Slot.Scalar(first);
    }

    /// <summary>
    /// Reads what cycle <paramref name="slot"/> was carrying when the previous
    /// evaluation ended. Emitted where the graph asks for the value; the
    /// <see cref="UnitWrite"/> that fills the cell comes later, which is what puts
    /// an evaluation between the two.
    /// </summary>
    public Slot UnitRead(int slot)
    {
        var first = Allocate(1);
        Add(new Op(OpCode.UnitRead, first, k: slot));
        return Slot.Scalar(first);
    }

    /// <summary>
    /// Hands a value to cycle <paramref name="slot"/> for the next evaluation.
    /// Returns nothing, because what this writes cannot be read again until the
    /// program runs anew.
    /// </summary>
    public void UnitWrite(int slot, Slot value) =>
        Add(new Op(OpCode.UnitWrite, -1, value.Component(0), k: slot));

    /// <summary>
    /// Reads what plane <paramref name="slot"/> was carrying at this pixel when
    /// it was last evaluated — <see cref="UnitRead"/> for a cycle the screen can
    /// see as well as hear.
    /// </summary>
    public Slot PlaneRead(int slot)
    {
        var first = Allocate(1);
        Add(new Op(OpCode.PlaneRead, first, k: slot));
        return Slot.Scalar(first);
    }

    /// <summary>Hands a value to plane <paramref name="slot"/> at this pixel, for the next evaluation of it.</summary>
    public void PlaneWrite(int slot, Slot value) =>
        Add(new Op(OpCode.PlaneWrite, -1, value.Component(0), k: slot));

    /// <summary>
    /// The same, for a cell holding a reading of a domain rather than a signal —
    /// see <see cref="OpCode.ClockWrite"/> for why the two are different ops.
    /// </summary>
    /// <remarks>
    /// The difference is the bound: a signal is clamped to the rails on its way
    /// into a cell, and that would be nonsense on a domain reading, since the
    /// clock passes sixteen after sixteen seconds and a cell that stopped there
    /// would take a module with it. Public because a module may legitimately
    /// remember where a domain had got to — a Sample keeps the position its last
    /// trigger arrived at. Reach for <see cref="UnitWrite"/> for a signal.
    /// </remarks>
    public void ClockWrite(int slot, Slot value) =>
        Add(new Op(OpCode.ClockWrite, -1, value.Component(0), k: slot));

    /// <summary>An op that writes three consecutive registers at once.</summary>
    internal Slot Triple(OpCode code, Slot a, Slot b, Slot c = default)
    {
        var first = Allocate(3);
        Add(new Op(code, first, a.Component(0), b.Component(0), c.Width == 0 ? -1 : c.Component(0)));
        return Slot.Color(first);
    }

    // --- convenience wrappers used all over the node catalog ---

    /// <summary>a + b</summary>
    public Slot Add(Slot a, Slot b) => Binary(OpCode.Add, a, b);

    /// <summary>a - b</summary>
    public Slot Sub(Slot a, Slot b) => Binary(OpCode.Sub, a, b);

    /// <summary>a * b</summary>
    public Slot Mul(Slot a, Slot b) => Binary(OpCode.Mul, a, b);

    /// <summary>a * the constant b</summary>
    public Slot Mul(Slot a, float b) => Binary(OpCode.Mul, a, Constant(b));

    /// <summary>a + the constant b</summary>
    public Slot Add(Slot a, float b) => Binary(OpCode.Add, a, Constant(b));

    /// <summary>Widens a scalar to three components; colors pass through.</summary>
    private Slot ToColor(Slot value)
    {
        if (value.Width == 3) return value;

        var first = Allocate(3);
        for (var i = 0; i < 3; i++)
            Add(new Op(OpCode.Copy, first + i, value.Base));
        return Slot.Color(first);
    }

    /// <summary>Narrows a color to a scalar using broadcast luma weights.</summary>
    private Slot ToScalar(Slot value)
    {
        if (value.Width == 1) return value;

        // Luma is only defined for RGB; anything else averages what it has, so
        // this stays total no matter what width a future sink introduces.
        if (value.Width != 3)
        {
            var sum = Slot.Scalar(value.Base);
            for (var i = 1; i < value.Width; i++)
                sum = Add(sum, Slot.Scalar(value.Base + i));
            return Mul(sum, 1f / value.Width);
        }

        var r = Mul(Slot.Scalar(value.Base + 0), 0.2126f);
        var g = Mul(Slot.Scalar(value.Base + 1), 0.7152f);
        var b = Mul(Slot.Scalar(value.Base + 2), 0.0722f);
        return Add(Add(r, g), b);
    }

    /// <summary>
    /// Packs one slot per channel into a contiguous block of exactly
    /// <paramref name="width"/> registers — the shape every renderer reads.
    /// Missing channels are silence; a single color channel passes straight
    /// through, which is the video case.
    /// </summary>
    internal Slot PackChannels(Slot[] channels, int width)
    {
        if (width == 3 && channels.Length == 1) return ToColor(channels[0]);

        // Resolve every source before allocating the block, so the copies are
        // emitted after the ops that produce what they read.
        var sources = new Slot[width];
        for (var i = 0; i < width; i++)
            sources[i] = i < channels.Length ? ToScalar(channels[i]) : Constant(0f);

        var first = Allocate(width);
        for (var i = 0; i < width; i++)
            Add(new Op(OpCode.Copy, first + i, sources[i].Base));

        return new Slot(first, width);
    }

    /// <summary>
    /// Copies <paramref name="values"/> into one contiguous block, each at its own
    /// width, so a renderer reading the result reads every one of them.
    /// </summary>
    internal Slot Gather(IReadOnlyList<Slot> values)
    {
        var width = 0;
        foreach (var value in values) width += value.Width;

        var first = Allocate(width);
        var at = first;

        foreach (var value in values)
            for (var i = 0; i < value.Width; i++)
                Add(new Op(OpCode.Copy, at++, value.Base + i));

        return new Slot(first, width);
    }

    /// <summary>Packs three scalars into a color occupying consecutive registers.</summary>
    public Slot Combine(Slot r, Slot g, Slot b)
    {
        var first = Allocate(3);
        Add(new Op(OpCode.Copy, first + 0, r.Component(0)));
        Add(new Op(OpCode.Copy, first + 1, g.Component(0)));
        Add(new Op(OpCode.Copy, first + 2, b.Component(0)));
        return Slot.Color(first);
    }

    /// <summary>Coerces a value to the width a port expects.</summary>
    public Slot Coerce(Slot value, int width) => width == 3 ? ToColor(value) : ToScalar(value);
}
