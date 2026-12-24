using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Packs;
using Shouldly;

namespace Flyback.Core.Tests.Language;

/// <summary>
/// A patch whose wires or numbers do not fit the pack installed, saved against another version
/// of it or damaged, compiles as one does whose built-in modules they do not fit.
/// </summary>
public class PackDamagedPatchTests
{
    private const string Gain = "ada.levels.gain";

    private static readonly ModuleCatalog Catalog = Levels();

    private static ModuleCatalog Levels()
    {
        var (catalog, issues) = PackModules.Into(NodeCatalog.BuiltIn, """
            pack ada.levels 1.1.0

            module gain(in = 0, amount = 0.5 in 0..1, trim = 0.25 in 0..2) = {
              out loud = in * amount * trim
              out same = in
            }
            """);

        issues.ShouldBeEmpty();

        return catalog;
    }

    private static (PatchBuilder Builder, NodeInstance Gain, NodeInstance Sink) Patched()
    {
        var b = new PatchBuilder(Catalog);
        var gain = b.Add(Gain);
        var sink = b.Add(OutputModule.TypeId, (OutputModule.VolumePort, 1f));

        b.Wire(b.Add("value", (0, 0.8f)), 0, gain, 0).Wire(gain, 0, sink, OutputModule.LeftPort);

        return (b, gain, sink);
    }

    private static double Heard(Patch patch)
    {
        var program = patch.CompileForAudio(Catalog).Program;
        var registers = program.AllocateRegisters();

        program.Evaluate(0d, 0d, 0d, registers, default, new DelayState(program, GlobalConstants.SampleRate));

        return registers[program.OutputBase];
    }

    [Fact]
    public void A_socket_added_since_it_was_saved_rests_on_its_default()
    {
        var (b, gain, _) = Patched();
        gain.InputValues = [0f, 1f];

        Heard(b.Patch).ShouldBe(0.8 * 0.25, 1e-6);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(7)]
    public void A_wire_to_a_socket_it_does_not_have_does_nothing(int port)
    {
        var (b, gain, sink) = Patched();
        var before = Heard(b.Patch);

        b.Patch.Connections.Add(new Connection(sink.Id, 0, gain.Id, port));
        b.Patch.Connections.Add(new Connection(gain.Id, port, sink.Id, OutputModule.RightPort));

        Heard(b.Patch).ShouldBe(before);
    }

    [Fact]
    public void Of_two_wires_into_one_socket_the_first_is_heard()
    {
        var (b, gain, _) = Patched();
        var before = Heard(b.Patch);

        b.Patch.Connections.Add(new Connection(b.Add("value", (0, 0.1f)).Id, 0, gain.Id, 0));

        Heard(b.Patch).ShouldBe(before);
    }

    [Fact]
    public void Of_two_wires_into_a_socket_it_feeds_the_first_is_heard()
    {
        var (b, _, sink) = Patched();
        var before = Heard(b.Patch);

        b.Patch.Connections.Add(new Connection(b.Add("value", (0, 0.7f)).Id, 0, sink.Id, OutputModule.LeftPort));

        Heard(b.Patch).ShouldBe(before);
    }

    /// <summary>'same' hands on 'in', so wired back to it there is nothing going round.</summary>
    [Fact]
    public void An_output_that_only_feeds_itself_gives_nought()
    {
        var b = new PatchBuilder(Catalog);
        var gain = b.Add(Gain, (0, 0.9f));
        var sink = b.Add(OutputModule.TypeId, (OutputModule.VolumePort, 1f));

        b.Wire(gain, 1, gain, 0).Wire(gain, 1, sink, OutputModule.LeftPort);

        PackExpansion.Expand(b.Patch, Catalog).Patch.Connections
            .ShouldAllBe(wire => wire.SourceNode != gain.Id && wire.TargetNode != gain.Id);
        Heard(b.Patch).ShouldBe(0d);
    }
}
