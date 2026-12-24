using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Shouldly;

namespace Flyback.Core.Tests.Graph;

/// <summary>
/// Sockets that are already carrying a signal with nothing patched into them: an
/// oscillator's <c>in</c> from Time, a pattern's <c>x</c> and <c>y</c> from
/// Coordinates.
/// </summary>
/// <remarks>
/// The rack's normalled jack, with the same rules the Output's <c>right</c> already
/// had. What is new is where the signal comes from: a module that is not in the
/// patch, held once for the whole program. Everything here runs against a catalog
/// passed by hand, so a plugin on this machine cannot change what it means.
/// </remarks>
public class NormalledTests
{
    private static readonly ModuleProvider Extras = new("test.extras", "Extra modules");

    private static ModuleCatalog Modules => NodeCatalog.BuiltIn;

    /// <summary>An oscillator into the screen, and nothing else.</summary>
    private static Patch Oscillating(out NodeInstance osc)
    {
        var b = new PatchBuilder(Modules);

        var output = b.Add(OutputModule.TypeId, 400, 0);
        osc = b.Add("osc.sine", 200, 0);

        b.Wire(osc, 0, output, OutputModule.ColorPort);
        return b.Patch;
    }

    private static int Count(CompileResult result, OpCode code) =>
        result.Program.Ops.Count(op => op.Code == code);

    [Fact]
    public void An_oscillator_with_nothing_patched_into_it_reads_the_clock()
    {
        var compiled = Oscillating(out _).CompileForVideo(Modules);

        compiled.Issues.ShouldBeEmpty();
        Count(compiled, OpCode.LoadT).ShouldBe(1);
    }

    /// <summary>
    /// The knob under a normalled socket is not read, which is what makes this a
    /// normal rather than a default. It is left in the file rather than erased —
    /// a wire pulled off a socket that was never normalled has to find its knob
    /// where it left it, and one rule for storing values is simpler than two.
    /// </summary>
    [Fact]
    public void The_value_stored_against_a_normalled_socket_is_not_read()
    {
        var patch = Oscillating(out var osc);
        osc.InputValues[0] = 0.25f;

        var compiled = patch.CompileForVideo(Modules);

        Count(compiled, OpCode.LoadT).ShouldBe(1);
        osc.InputValues[0].ShouldBe(0.25f);
    }

    [Fact]
    public void A_wire_overrides_the_normal_and_unplugging_brings_it_back()
    {
        var b = new PatchBuilder(Modules);

        var output = b.Add(OutputModule.TypeId, 400, 0);
        var osc = b.Add("osc.sine", 200, 0);
        var coords = b.Add(SourceModules.CoordTypeId, 0, 0);

        b.Wire(osc, 0, output, OutputModule.ColorPort);
        b.Wire(coords, SourceModules.CoordXPort, osc, 0);

        Count(b.Patch.CompileForVideo(Modules), OpCode.LoadT).ShouldBe(0);

        b.Patch.Disconnect(osc.Id, 0);

        Count(b.Patch.CompileForVideo(Modules), OpCode.LoadT).ShouldBe(1);
    }

    /// <summary>
    /// One hidden instance however many sockets read it, which is the whole of
    /// what "shared" buys: four oscillators cost one load, not four.
    /// </summary>
    [Fact]
    public void Every_socket_normalled_to_the_same_module_shares_one_instance()
    {
        var b = new PatchBuilder(Modules);

        var output = b.Add(OutputModule.TypeId, 600, 0);
        var mix = b.Add("math.add", 400, 0);

        b.Wire(b.Add("osc.sine", 200, 0), 0, mix, 0);
        b.Wire(b.Add("osc.saw", 200, 100), 0, mix, 1);
        b.Wire(mix, 0, output, OutputModule.ColorPort);

        Count(b.Patch.CompileForVideo(Modules), OpCode.LoadT).ShouldBe(1);
    }

    /// <summary>
    /// A pattern module placed and left alone draws its pattern across the
    /// picture rather than sampling one point of it — the Coordinates half of
    /// the same rule.
    /// </summary>
    [Fact]
    public void A_pattern_with_nothing_patched_into_it_reads_the_pixels_position()
    {
        var b = new PatchBuilder(Modules);

        var output = b.Add(OutputModule.TypeId, 400, 0);
        var rings = b.Add("pattern.rings", 200, 0);

        b.Wire(rings, 0, output, OutputModule.ColorPort);

        var compiled = b.Patch.CompileForVideo(Modules);

        Count(compiled, OpCode.LoadX).ShouldBe(1);
        Count(compiled, OpCode.LoadY).ShouldBe(1);
    }

    /// <summary>
    /// The x and y of one hidden Coordinates, not two of them, and not one each
    /// per module that asks.
    /// </summary>
    [Fact]
    public void Two_modules_normalled_to_Coordinates_share_one_of_it()
    {
        var b = new PatchBuilder(Modules);

        var output = b.Add(OutputModule.TypeId, 600, 0);
        var mix = b.Add("math.add", 400, 0);

        b.Wire(b.Add("pattern.rings", 200, 0), 0, mix, 0);
        b.Wire(b.Add("pattern.checker", 200, 100), 0, mix, 1);
        b.Wire(mix, 0, output, OutputModule.ColorPort);

        var compiled = b.Patch.CompileForVideo(Modules);

        Count(compiled, OpCode.LoadX).ShouldBe(1);
        Count(compiled, OpCode.LoadY).ShouldBe(1);
    }

    /// <summary>
    /// A socket normalled to a module the catalog does not hold falls back to
    /// its knob rather than to silence — and the complaint about a domain that
    /// never moves, which every built-in has outgrown, means what it always did
    /// there.
    /// </summary>
    [Fact]
    public void A_normal_naming_a_module_that_is_not_installed_falls_back_to_the_knob()
    {
        var absent = new NodeDef(
            "test.extras.orbit", "Orbit", "Test",
            [new PortSpec("in", NormalledTo: new PortNormal("test.extras.nowhere"), Domain: true)],
            [new PortSpec("out")],
            (em, i) => [em.Mul(i[0], 2f)]);

        var catalog = NodeCatalog.BuiltIn.With(Extras, [absent]).Catalog;

        var b = new PatchBuilder(catalog);
        var output = b.Add(OutputModule.TypeId, 400, 0);
        var orbit = b.Add("test.extras.orbit", 200, 0);

        orbit.InputValues[0] = 0.5f;
        b.Wire(orbit, 0, output, OutputModule.ColorPort);

        var compiled = b.Patch.CompileForVideo(catalog);

        Count(compiled, OpCode.LoadT).ShouldBe(0);
        compiled.Issues.ShouldContain(i => i.Message.Contains("never moves"));
        compiled.Issues.ShouldAllBe(i => i.Severity == IssueSeverity.Warning);
    }

    /// <summary>
    /// A plugin may normal one of its own sockets to a module the engine ships,
    /// which is why a normal names a type id rather than holding a definition.
    /// </summary>
    [Fact]
    public void A_plugins_socket_may_be_normalled_to_a_module_the_engine_ships()
    {
        var borrowing = new NodeDef(
            "test.extras.orbit", "Orbit", "Test",
            [new PortSpec("in", NormalledTo: NodeCatalog.Clock, Domain: true)],
            [new PortSpec("out")],
            (em, i) => [em.Mul(i[0], 2f)]);

        var catalog = NodeCatalog.BuiltIn.With(Extras, [borrowing]).Catalog;

        var b = new PatchBuilder(catalog);
        var output = b.Add(OutputModule.TypeId, 400, 0);

        b.Wire(b.Add("test.extras.orbit", 200, 0), 0, output, OutputModule.ColorPort);

        var compiled = b.Patch.CompileForVideo(catalog);

        compiled.Issues.ShouldBeEmpty();
        Count(compiled, OpCode.LoadT).ShouldBe(1);
    }

    [Fact]
    public void A_normalled_socket_is_named_by_the_module_and_the_output_it_reads()
    {
        var osc = Modules.Require("osc.sine");
        var rings = Modules.Require("pattern.rings");

        Modules.Normalled(osc.Inputs[0]).ShouldBe("Time t");
        Modules.Normalled(rings.Inputs[0]).ShouldBe("Coordinates x");
        Modules.Normalled(rings.Inputs[1]).ShouldBe("Coordinates y");

        // A socket on its own knob has nothing driving it and is named nothing.
        Modules.Normalled(osc.Inputs[1]).ShouldBeNull();
    }

    /// <summary>
    /// Named by the catalog that is being compiled against rather than by the
    /// installed one: the same socket is on its knob wherever the module it
    /// names is not loaded, and the editor has to say so.
    /// </summary>
    [Fact]
    public void A_normal_that_is_not_installed_is_named_nothing()
    {
        var absent = new PortSpec("in", NormalledTo: new PortNormal("test.extras.nowhere"));

        NodeCatalog.BuiltIn.Normalled(absent).ShouldBeNull();
    }

    [Theory]
    [InlineData(OutputModule.TypeId, "right", "left")]
    [InlineData(ChordModules.AutoChordTypeId, "note", "tonic")]
    [InlineData("osc.sine", "in", "Time t")]
    [InlineData("osc.sine", "freq", null)]
    public void What_drives_an_unwired_input_is_named_an_earlier_input_or_a_module(string typeId, string input, string? driver)
    {
        var def = Modules.Require(typeId);
        var port = Enumerable.Range(0, def.Inputs.Count).Single(i => def.Inputs[i].Name == input);

        Modules.Driver(def, port).ShouldBe(driver);
        Modules.Turns(def, port).ShouldBe(driver is null);
        Modules.Unwired(def, port).ShouldBe(driver is null ? def.Inputs[port].Unwired : $"reads {driver}");
    }

    /// <summary>An input that does nothing until wired has a number of its own and still no knob.</summary>
    [Fact]
    public void An_input_that_wants_a_wire_has_no_knob()
    {
        var output = Modules.Require(OutputModule.TypeId);

        Modules.Driver(output, OutputModule.LeftPort).ShouldBeNull();
        Modules.Turns(output, OutputModule.LeftPort).ShouldBeFalse();
    }

    /// <summary>The one question every knob, number and printing asks agrees with the program: a driven input's number is never read.</summary>
    [Fact]
    public void No_number_stored_under_a_driven_input_is_heard()
    {
        var driven = 0;

        foreach (var def in Modules.All.Where(d => d.Sinks != ModuleSinks.Video))
        {
            for (var port = 0; port < def.Inputs.Count; port++)
            {
                if (Modules.Driver(def, port) is null) continue;

                driven++;
                Heard(def, port, 0.25f).ShouldBe(Heard(def, port, 0.75f), $"'{def.Inputs[port].Name}' on {def.TypeId}");
            }
        }

        driven.ShouldBeGreaterThan(10);
    }

    private static IEnumerable<(OpCode, int, int, int, int, float)> Heard(NodeDef def, int port, float number)
    {
        var b = new PatchBuilder(Modules);
        var output = b.Add(OutputModule.TypeId, 400, 0);
        var node = def.TypeId == OutputModule.TypeId ? output : b.Add(def.TypeId, 200, 0);

        node.InputValues[port] = number;
        if (node == output) b.Wire(b.Add("osc.sine", 0, 0), 0, output, OutputModule.LeftPort);
        else if (def.Outputs.Count > 0) b.Wire(node, 0, output, OutputModule.LeftPort);

        return [.. b.Patch.CompileForAudio(Modules).Program.Ops.Select(o => (o.Code, o.Out, o.A, o.B, o.C, o.K))];
    }
}
