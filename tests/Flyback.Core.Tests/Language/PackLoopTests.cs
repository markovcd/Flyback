using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Language;
using Shouldly;
using static Flyback.Core.Tests.Language.Packs;

namespace Flyback.Core.Tests.Language;

/// <summary>
/// A loop inside a pack's module: delayed where the text writes <c>&lt;-</c>, so what it keeps
/// is what the text holds, and nothing on the picture where it is for the sound.
/// </summary>
public class PackLoopTests
{
    /// <summary>A lowpass whose held value two modules read, over a module that only hands it on.</summary>
    private const string Handed = """
        pack ada.lag 1.0.0
        module lag(in = 0, gain = 0.25) = {
          let held = add(a: 0)
          let through = (in - held) * gain
          let low = through + held
          held.b <- low + through
          out low
        }
        """;

    /// <summary>The same, each of the two reading it for itself.</summary>
    private const string Read = """
        pack ada.lag 1.0.0
        module lag(in = 0, gain = 0.25) = {
          let gap = sub(a: in)
          let through = gap * gain
          let low = add(a: through)
          let next = low + through
          gap.b <- next
          low.b <- next
          out low
        }
        """;

    private static double[] Heard(string pack, string patch, int samples)
    {
        var catalog = Catalog(pack);
        var program = Built(patch, catalog).CompileForAudio(catalog).Program;
        var memory = new DelayState(program, GlobalConstants.SampleRate);
        var registers = program.AllocateRegisters();
        var heard = new double[samples];

        for (var i = 0; i < samples; i++)
        {
            program.Evaluate(0d, 0d, i / (double)GlobalConstants.SampleRate, registers, default, memory);
            heard[i] = registers[program.OutputBase];
        }

        return heard;
    }

    [Theory]
    [InlineData(Handed)]
    [InlineData(Read)]
    public void A_value_two_modules_read_is_kept_once(string pack)
    {
        var catalog = Catalog(pack);
        var program = Built("ada.lag.lag(in: 1) |> out.left", catalog).CompileForAudio(catalog).Program;

        program.PlaneCount.ShouldBe(1);
        program.Ops.Count(op => op.Code == OpCode.PlaneRead).ShouldBe(1);
        program.Ops.Count(op => op.Code == OpCode.PlaneWrite).ShouldBe(1);
    }

    [Theory]
    [InlineData(Handed)]
    [InlineData(Read)]
    public void It_is_what_the_sample_before_left(string pack)
    {
        var heard = Heard(pack, "ada.lag.lag(in: 1) |> out.left\nout.volume = 1", 4);
        var held = 0d;

        foreach (var sample in heard)
        {
            var through = (1d - held) * 0.25d;

            sample.ShouldBe(through + held, 1e-9);
            held += 2 * through;
        }
    }

    /// <summary>Two back-wires in one ring are one loop, and a loop is one evaluation deep.</summary>
    [Fact]
    public void A_ring_written_with_two_back_wires_is_delayed_once()
    {
        const string pack = """
            pack ada.count 1.0.0
            module count(by = 1) = {
              let first = add(a: 0)
              let second = add(a: by)
              first.b <- second
              second.b <- first
              out second
            }
            """;

        Heard(pack, "ada.count.count(by: 1) |> out.left\nout.volume = 1", 4).ShouldBe([1d, 2d, 3d, 4d]);
    }

    /// <summary>
    /// A module with one output on two of its inputs, one of them by a back-wire, reads it now:
    /// what closes the loop is the other back-wire.
    /// </summary>
    [Fact]
    public void An_ordinary_wire_beside_a_back_wire_is_not_late()
    {
        const string pack = """
            pack ada.twice 1.0.0
            module twice(by = 1) = {
              let held = add(a: by)
              let both = add(a: held)
              held.b <- both
              both.b <- held
              out both
            }
            """;

        Heard(pack, "ada.twice.twice(by: 1) |> out.left\nout.volume = 0.05", 3).ShouldBe([0.1d, 0.3d, 0.7d], 1e-6);
    }

    /// <summary>A back-wire that comes back to nothing is a wire like any other.</summary>
    [Fact]
    public void A_back_wire_that_closes_no_loop_is_not_late()
    {
        const string pack = """
            pack ada.sum 1.0.0
            module sum(in = 0) = {
              let both = add(a: 1)
              both.b <- in * 2
              out both
            }
            """;
        var catalog = Catalog(pack);
        var patch = Built("ada.sum.sum(in: 3) |> out.left\nout.volume = 1", catalog);

        patch.CompileForAudio(catalog).Program.PlaneCount.ShouldBe(0);
        Heard(pack, "ada.sum.sum(in: 3) |> out.left\nout.volume = 1", 1).ShouldBe([7d]);
    }

    /// <summary>Two copies keep a value each.</summary>
    [Fact]
    public void Each_placed_module_keeps_its_own()
    {
        var catalog = Catalog(Handed);
        var patch = Built("ada.lag.lag(in: 1) + ada.lag.lag(in: 2, gain: 0.5) |> out.left", catalog);

        patch.CompileForAudio(catalog).Program.PlaneCount.ShouldBe(2);
    }

    /// <summary>The picture is what the module gives where nothing remembers, and costs only that.</summary>
    [Fact]
    public void What_the_module_stands_aside_for_on_the_picture_is_not_worked_out_there()
    {
        const string pack = """
            pack ada.lag 1.0.0
            module lag(in = 0, mix = 1) = {
              let clock = interval()
              let held = add(a: 0)
              let low = held + (in - held) * 0.25
              held.b <- low
              out out = math.mix(in, low, mix * clock.remembers)
              out low = low
            }
            """;
        var catalog = Catalog(pack);

        var aside = Built("ada.lag.lag(in: x).out |> out.color", catalog).CompileForVideo(catalog).Program;

        aside.PlaneCount.ShouldBe(0);
        aside.Ops.ShouldNotContain(op => op.Code == OpCode.Sub || op.Code == OpCode.Mul);

        // Read as it is, the loop is one a picture keeps.
        Built("ada.lag.lag(in: x).low |> out.color", catalog).CompileForVideo(catalog).Program.PlaneCount.ShouldBe(1);
    }
}
