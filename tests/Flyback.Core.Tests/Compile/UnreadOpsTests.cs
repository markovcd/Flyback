using CsCheck;
using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Shouldly;

namespace Flyback.Core.Tests.Compile;

/// <summary>
/// <see cref="Emitter.ToProgram(Slot, bool, out StateOwners)"/> — the program without the ops nothing
/// reads.
/// </summary>
/// <remarks>
/// A module is emitted whole, so what is pinned here is that an output no wire
/// takes costs nothing, and the two things that must survive it: whatever the
/// program remembers, and the order its memory is handed out in.
/// </remarks>
public class UnreadOpsTests
{
    [Fact]
    public void An_op_nothing_reads_is_left_out()
    {
        var em = new Emitter();
        var x = em.Load(OpCode.LoadX);
        var wanted = em.Unary(OpCode.Sin, x);

        em.Unary(OpCode.Cos, x);

        var program = em.ToProgram(wanted, remembers: true, out _);

        program.Select(op => op.Code).ShouldBe([OpCode.LoadX, OpCode.Sin]);
    }

    /// <summary>What an unread op read goes with it, however long the chain.</summary>
    [Fact]
    public void Nor_is_anything_that_fed_only_that()
    {
        var em = new Emitter();
        var wanted = em.Load(OpCode.LoadX);
        var unread = em.Load(OpCode.LoadY);

        for (var i = 0; i < 5; i++) unread = em.Unary(OpCode.Sin, unread);

        em.ToProgram(wanted, remembers: true, out _).Select(op => op.Code).ShouldBe([OpCode.LoadX]);
    }

    [Fact]
    public void The_answer_is_the_one_the_whole_program_gives()
    {
        var em = new Emitter();
        var x = em.Load(OpCode.LoadX);
        var wanted = em.Add(em.Mul(em.Unary(OpCode.Sin, x), 3f), 0.25f);

        em.Ternary(OpCode.Noise3, x, em.Constant(7f), em.Load(OpCode.LoadT));

        var whole = new CompiledPatch(em.ToProgram(), em.RegisterCount, wanted.Base, 1);
        var swept = new CompiledPatch(em.ToProgram(wanted, remembers: true, out _), em.RegisterCount, wanted.Base, 1);

        swept.Ops.Length.ShouldBeLessThan(whole.Ops.Length);

        var a = whole.AllocateRegisters();
        var b = swept.AllocateRegisters();

        foreach (var at in new[] { -1d, -0.3, 0d, 0.5, 1d })
        {
            whole.Evaluate(at, 0, 2d, a, default);
            swept.Evaluate(at, 0, 2d, b, default);

            b[wanted.Base].ShouldBe(a[wanted.Base]);
        }
    }

    /// <summary>A color op is one op, so one channel read keeps all three.</summary>
    [Fact]
    public void One_channel_of_a_color_keeps_the_op_that_wrote_it()
    {
        var em = new Emitter();
        var x = em.Load(OpCode.LoadX);
        var color = em.Triple(OpCode.HsvToRgb, x, em.Constant(1f), em.Constant(1f));

        var program = em.ToProgram(Slot.Scalar(color.Base + 2), remembers: true, out _);

        program.Count(op => op.Code == OpCode.HsvToRgb).ShouldBe(1);
    }

    /// <summary>
    /// A write is read by the next evaluation and by no register, so it is kept
    /// along with everything it is worked out from.
    /// </summary>
    [Fact]
    public void What_the_program_remembers_is_kept()
    {
        var em = new Emitter();
        var cell = em.AllocateUnitSlot();
        var wanted = em.UnitRead(cell);

        em.UnitWrite(cell, em.Add(em.Unary(OpCode.Sin, em.Load(OpCode.LoadT)), 0.5f));

        var program = em.ToProgram(wanted, remembers: true, out _);

        program.Length.ShouldBe(em.ToProgram().Length);
    }

    /// <summary>
    /// Delay lines and phase cells are handed out in the order their ops run, and
    /// <see cref="StateOwners"/> names their modules in that order — so one left
    /// out would give every one after it its neighbor's past.
    /// </summary>
    [Fact]
    public void An_op_that_owns_memory_by_position_is_kept_unread()
    {
        var em = new Emitter();
        var t = em.Load(OpCode.LoadT);
        var half = em.Constant(0.5f);

        em.DelayLine(OpCode.Delay, t, half, half, 1f);
        em.Phase(t, half, half);

        var wanted = em.DelayLine(OpCode.Delay, t, half, half, 2f);

        var program = new CompiledPatch(em.ToProgram(wanted, remembers: true, out _), em.RegisterCount, wanted.Base, 1);

        program.DelayLengths.ShouldBe([1f, 2f]);
        program.PhaseCount.ShouldBe(1);
        em.Owners.Delays.Count.ShouldBe(program.DelayLengths.Count);
    }

    /// <summary>A plane is a value a pixel, so one only its own loop reads is left out, and the rest close up behind it.</summary>
    [Fact]
    public void A_plane_nothing_reads_goes_with_its_loop_and_the_others_keep_their_owners()
    {
        var em = new Emitter { Owner = Guid.NewGuid() };
        var x = em.Load(OpCode.LoadX);
        var unread = em.AllocatePlaneSlot();

        em.PlaneWrite(unread, em.Add(em.PlaneRead(unread), 1f));

        var owner = em.Owner = Guid.NewGuid();
        var plane = em.AllocatePlaneSlot();
        var wanted = em.Add(em.PlaneRead(plane), x);

        em.PlaneWrite(plane, em.Unary(OpCode.Sin, wanted));

        // Twice, as asking leaves the emitter as it was.
        for (var asked = 0; asked < 2; asked++)
        {
            var program = em.ToProgram(wanted, true, out var owners);

            program.Select(op => op.Code).ShouldBe([OpCode.LoadX, OpCode.PlaneRead, OpCode.Add, OpCode.Sin, OpCode.PlaneWrite]);
            program.Where(op => op.Code is OpCode.PlaneRead or OpCode.PlaneWrite).ShouldAllBe(op => (int)op.K == 0);
            owners.Planes.ShouldBe([owner]);
        }
    }

    /// <summary>A plane read only by what fills another is still read.</summary>
    [Fact]
    public void A_plane_that_feeds_a_plane_that_is_read_is_kept()
    {
        var em = new Emitter();
        var first = em.AllocatePlaneSlot();
        var second = em.AllocatePlaneSlot();
        var wanted = em.PlaneRead(second);
        var before = em.PlaneRead(first);

        em.PlaneWrite(first, em.Load(OpCode.LoadX));
        em.PlaneWrite(second, before);

        em.ToProgram(wanted, remembers: true, out _).Length.ShouldBe(em.ToProgram().Length);
    }

    /// <summary>
    /// On the picture a cell is nought, so a module that mixes itself out by
    /// <see cref="Emitter.HasMemory"/> costs what it hands through.
    /// </summary>
    [Fact]
    public void Where_nothing_remembers_what_memory_turns_off_is_left_out()
    {
        var em = new Emitter();
        var dry = em.Load(OpCode.LoadX);
        var cell = em.AllocateUnitSlot();
        var wet = em.Add(em.Unary(OpCode.Sin, dry), em.UnitRead(cell));

        em.UnitWrite(cell, wet);

        var wanted = em.Ternary(OpCode.Mix, dry, wet, em.Mul(em.Load(OpCode.LoadY), em.HasMemory()));

        em.ToProgram(wanted, remembers: false, out _).Select(op => op.Code).ShouldBe([OpCode.LoadX, OpCode.Copy]);
        em.ToProgram(wanted, remembers: true, out _).Length.ShouldBe(em.ToProgram().Length);
    }

    /// <summary>What a cell settles is followed through every step it settles, and a cell the clock fills is one.</summary>
    [Fact]
    public void What_memory_turns_off_is_followed_through_what_it_turns_off()
    {
        var em = new Emitter();
        var dry = em.Load(OpCode.LoadX);
        var wet = em.Unary(OpCode.Sin, dry);

        em.Interval();

        var off = em.Unary(OpCode.Copy, em.Mul(em.Mul(em.HasMemory(), dry), wet));
        var wanted = em.Ternary(OpCode.Mix, dry, wet, em.Ternary(OpCode.Mix, off, wet, off));

        em.ToProgram(wanted, remembers: false, out _).Select(op => op.Code).ShouldBe([OpCode.LoadX, OpCode.Copy]);
    }

    /// <summary>
    /// Leaving it out leaves the number as it was, over programs of whatever reads the cells,
    /// run as the picture runs them.
    /// </summary>
    [Fact]
    public void Leaving_out_what_memory_turns_off_changes_no_number() =>
        Gen.Select(Gen.Int[0, 6], Gen.Int[0, 100], Gen.Int[0, 100], Gen.Int[0, 100]).Array[1, 30].Sample(steps =>
        {
            var em = new Emitter();
            var cell = em.AllocateUnitSlot();
            var made = new List<Slot> { em.Load(OpCode.LoadX), em.Load(OpCode.LoadY), em.Constant(0.5f), em.HasMemory(), em.UnitRead(cell) };

            foreach (var (kind, a, b, c) in steps)
            {
                var (one, two, three) = (made[a % made.Count], made[b % made.Count], made[c % made.Count]);

                made.Add(kind switch
                {
                    0 => em.Add(one, two),
                    1 or 2 => em.Mul(em.Unary(OpCode.Sin, one), two),
                    3 or 4 => em.Ternary(OpCode.Mix, one, two, em.Unary(OpCode.Sin, three)),
                    5 => em.Ternary(OpCode.Mix, one, two, em.Mul(em.HasMemory(), em.Unary(OpCode.Cos, three))),
                    _ => em.Unary(OpCode.Copy, one),
                });
            }

            em.UnitWrite(cell, made[^1]);

            Out(em.ToProgram(made[^1], remembers: false, out _)).ShouldBe(Out(em.ToProgram()));

            double Out(Op[] ops)
            {
                var program = new CompiledPatch(ops, em.RegisterCount, made[^1].Base, 1);
                var registers = program.AllocateRegisters();

                program.Evaluate(0.3d, -0.7d, 0d, registers, default);
                return registers[program.OutputBase];
            }
        });

    /// <summary>
    /// The two it does change, which a shader never promised to keep: which nought it is, and
    /// an infinity a cell turned off, which was no number and is now left out.
    /// </summary>
    [Fact]
    public void What_a_nought_would_do_to_infinity_or_to_a_sign_is_not_kept()
    {
        var em = new Emitter();
        var minus = em.Constant(-1f);
        var side = em.Binary(OpCode.Atan2, em.Mul(em.HasMemory(), minus), minus);
        var endless = em.Mul(em.HasMemory(), em.Constant(float.PositiveInfinity));

        Out(em.ToProgram(), side).ShouldBe(-Math.PI, 1e-6);
        Out(em.ToProgram(side, remembers: false, out _), side).ShouldBe(Math.PI, 1e-6);
        Out(em.ToProgram(), endless).ShouldBe(double.NaN);
        Out(em.ToProgram(endless, remembers: false, out _), endless).ShouldBe(0d);

        double Out(Op[] ops, Slot wanted)
        {
            var program = new CompiledPatch(ops, em.RegisterCount, wanted.Base, 1);
            var registers = program.AllocateRegisters();

            program.Evaluate(0d, 0d, 0d, registers, default);
            return registers[program.OutputBase];
        }
    }

    /// <summary>
    /// Where it matters: Coordinates measures a radius and an angle for every
    /// patch that reads x from it.
    /// </summary>
    [Fact]
    public void An_output_no_wire_takes_costs_the_patch_nothing()
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var coord = b.Add("coord", 0, 0);
        var sink = b.Add(OutputModule.TypeId, 400, 0);

        b.Wire(coord, 0, sink, OutputModule.ColorPort);

        var program = b.Patch.CompileForVideo(NodeCatalog.BuiltIn).Program;

        program.Ops.ShouldNotContain(op => op.Code == OpCode.Hypot || op.Code == OpCode.Atan2);
    }
}
