using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Language;
using Flyback.Engine.Measure;
using Flyback.Engine.Packs;
using Shouldly;

namespace Flyback.Core.Tests.Language;

/// <summary>
/// A pack's module placed in a patch: one module with its sockets in the catalog, the same
/// instrument as its body written out when compiled.
/// </summary>
public class PackPlacingTests
{
    private const string Echoes = """
        pack ada.echoes 1.0.0

        def twice(v) = v * 2

        /// A wobble, louder than asked.
        /// category: Oscillators
        module wobble(rate = 3, level = 0.25) = sine(freq: rate, amp: level)

        module doubled(in = 0) = twice(in)

        /// Two copies of what comes in, one turned over.
        module split(in = 0) = (in, in * -1)

        // Not offered: placing nothing.
        sine(freq: 1000) |> out.left
        """;

    private static ModuleCatalog Catalog(string source = Echoes)
    {
        var (catalog, issues) = PackModules.Into(NodeCatalog.BuiltIn, source);

        issues.ShouldBeEmpty();

        return catalog;
    }

    private static Patch Built(string source, ModuleCatalog catalog)
    {
        var load = PatchLanguage.Build(source, catalog);

        load.Issues.ShouldBeEmpty(load.Report);

        return load.Patch;
    }

    private static IEnumerable<(OpCode, int, int, int, int, float)> Fingerprint(CompiledPatch program) =>
        program.Ops.Select(o => (o.Code, o.Out, o.A, o.B, o.C, o.K));

    private static void SameSound(Patch actual, ModuleCatalog catalog, Patch expected) =>
        Fingerprint(actual.CompileForAudio(catalog).Program)
            .ShouldBe(Fingerprint(expected.CompileForAudio(NodeCatalog.BuiltIn).Program));

    [Fact]
    public void A_pack_module_is_one_module_in_the_catalog_with_its_sockets_and_card()
    {
        var def = Catalog().Get("ada.echoes.wobble").ShouldNotBeNull();

        def.Name.ShouldBe("Wobble");
        def.Category.ShouldBe("Oscillators");
        def.Description.ShouldBe("A wobble, louder than asked.");
        def.Inputs.Select(p => (p.Name, p.Default)).ShouldBe([("rate", 3f), ("level", 0.25f)]);
        def.Outputs.Select(p => p.Name).ShouldBe(["out"]);
    }

    [Fact]
    public void A_module_ending_with_two_things_has_two_outputs() =>
        Catalog().Get("ada.echoes.split").ShouldNotBeNull().Outputs.Select(p => p.Name).ShouldBe(["out_1", "out_2"]);

    [Fact]
    public void Placed_it_is_one_module_on_the_canvas()
    {
        var patch = Built("ada.echoes.wobble(rate: 5) |> out.left", Catalog());

        patch.Nodes.Select(n => n.TypeId).Order().ShouldBe(["ada.echoes.wobble", "output"]);
    }

    [Fact]
    public void Placed_it_sounds_as_its_body_written_out()
    {
        var catalog = Catalog();

        SameSound(
            Built("ada.echoes.wobble(rate: 5) |> out.left", catalog), catalog,
            Built("sine(freq: 5, amp: 0.25) |> out.left", NodeCatalog.BuiltIn));
    }

    [Fact]
    public void A_wire_into_a_socket_runs_to_where_the_body_reads_it()
    {
        var catalog = Catalog();

        SameSound(
            Built("ada.echoes.wobble(rate: saw(freq: 2)) |> out.left", catalog), catalog,
            Built("sine(freq: saw(freq: 2), amp: 0.25) |> out.left", NodeCatalog.BuiltIn));
    }

    [Fact]
    public void A_def_the_pack_keeps_to_itself_works_inside_its_module()
    {
        var catalog = Catalog();

        SameSound(
            Built("saw(freq: 2) |> ada.echoes.doubled() |> out.left", catalog), catalog,
            Built("saw(freq: 2) * 2 |> out.left", NodeCatalog.BuiltIn));
    }

    [Fact]
    public void Each_output_carries_its_own_part()
    {
        var catalog = Catalog();

        SameSound(
            Built("""
                let parts = saw(freq: 2) |> ada.echoes.split()
                parts.out_1 |> out.left
                parts.out_2 |> out.right
                """, catalog), catalog,
            Built("""
                let s = saw(freq: 2)
                s |> out.left
                s * -1 |> out.right
                """, NodeCatalog.BuiltIn));
    }

    [Fact]
    public void Expanding_leaves_the_patch_as_it_was()
    {
        var catalog = Catalog();
        var patch = Built("ada.echoes.wobble() |> out.left", catalog);
        var before = patch.Nodes.Select(n => n.Id).ToList();

        patch.CompileForAudio(catalog);

        patch.Nodes.Select(n => n.Id).ShouldBe(before);
    }

    [Fact]
    public void Two_compiles_name_the_inside_the_same_so_what_it_remembers_carries_over()
    {
        var catalog = Catalog();
        var patch = Built("ada.echoes.wobble() |> out.left", catalog);

        PackExpansion.Expand(patch, catalog).Patch.Nodes.Select(n => n.Id)
            .ShouldBe(PackExpansion.Expand(patch, catalog).Patch.Nodes.Select(n => n.Id));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_panel_knob_linked_to_a_socket_turns_what_the_body_reads_there(bool played)
    {
        var catalog = Catalog();

        Fingerprint(Turned("ada.echoes.wobble() |> out.left", catalog, "ada.echoes.wobble", "rate").CompileForAudio(catalog, played: played).Program)
            .ShouldBe(Fingerprint(Turned("sine(freq: 3, amp: 0.25) |> out.left", NodeCatalog.BuiltIn, "osc.sine", "freq").CompileForAudio(NodeCatalog.BuiltIn, played: played).Program));
    }

    [Fact]
    public void A_panel_knob_turns_an_input_that_is_handed_straight_out()
    {
        const string pack = "pack ada.wires 1.0.0\nmodule wire(in = 0 in 0..8) = in";
        var catalog = Catalog(pack);

        SameSound(
            Turned("ada.wires.wire() |> out.left", catalog, "ada.wires.wire", "in"), catalog,
            Turned("value() |> out.left", NodeCatalog.BuiltIn, "value", "value"));
    }

    [Fact]
    public void An_unwired_input_holds_still_a_socket_that_would_otherwise_run_on_time()
    {
        var catalog = Catalog("pack ada.still 1.0.0\nmodule still(at = 0.25) = sine(in: at, freq: 1)");

        SameSound(
            Built("ada.still.still() |> out.left", catalog), catalog,
            Built("sine(in: value(0.25), freq: 1) |> out.left", NodeCatalog.BuiltIn));
    }

    /// <summary>A patch with one knob, at a quarter, linked to a socket over 0 to 8.</summary>
    private static Patch Turned(string source, ModuleCatalog catalog, string type, string socket)
    {
        var patch = Built(source, catalog);
        var knob = patch.AddControl("Glow", 0.25f);
        var port = catalog.Require(type).Inputs.Select(p => p.Name).ToList().IndexOf(socket);

        ControlMap.Link(patch.Nodes.Single(n => n.TypeId == type), port, new ControlLink(knob.Id, 0f, 8f));

        return patch;
    }

    [Fact]
    public void A_module_switched_off_hands_its_in_on()
    {
        var catalog = Catalog();
        var patch = Built("""
            let parts = saw(freq: 2) |> ada.echoes.split()
            parts.out_2 |> out.left
            off parts
            """, catalog);

        SameSound(patch, catalog, Built("saw(freq: 2) |> out.left", NodeCatalog.BuiltIn));
    }

    /// <summary>As a wire from any module switched off with nothing to hand on, which is no wire at all.</summary>
    [Fact]
    public void A_module_switched_off_with_nothing_wired_into_it_leaves_its_readers_on_their_own_numbers()
    {
        var catalog = Catalog();

        SameSound(Built(Reading("ada.echoes.wobble()"), catalog), catalog, Built(Reading("sine()"), NodeCatalog.BuiltIn));

        static string Reading(string off) => $"""
            let silent = {off}
            let heard = sine(freq: 3)
            silent |> heard.freq
            heard |> out.left
            off silent
            """;
    }

    /// <summary>Whatever reads the input inside: a knob, a socket that runs on Time, or the module's own output.</summary>
    [Theory]
    [InlineData("module still(at = 0.25) = 0.5 * at")]
    [InlineData("module still(at = 0.25) = sine(in: at, freq: 1)")]
    [InlineData("module still(at = 0.25) = at")]
    public void An_input_nothing_arrives_at_rests_on_its_own_number(string module)
    {
        var catalog = Catalog($"pack ada.still 1.0.0\n{module}");
        var unwired = Heard("ada.still.still() |> out.left");

        Heard("let lfo = sine()\nlfo |> ada.still.still() |> out.left\noff lfo").ShouldBe(unwired);
        Heard("receive(bus: \"nobody\") |> ada.still.still() |> out.left").ShouldBe(unwired);

        IEnumerable<(OpCode, int, int, int, int, float)> Heard(string source) =>
            Fingerprint(Built(source, catalog).CompileForAudio(catalog).Program);
    }

    /// <summary>Two copies of a module with a bus inside, in a patch with a bus of that name: three buses, none hearing another.</summary>
    [Fact]
    public void A_bus_inside_a_module_is_that_copys_own()
    {
        var catalog = Catalog("pack ada.bus 1.0.0\nmodule thru(at = 0) = {\n  at |> send(bus: \"a\")\n  receive(bus: \"a\") * 0.5\n}");

        var patch = Built("""
            sine(freq: 1) |> ada.bus.thru() |> out.left
            saw(freq: 2) |> ada.bus.thru() |> out.right
            sine(freq: 3) |> send(bus: "a")
            receive(bus: "a") |> out.volume
            """, catalog);

        SameSound(patch, catalog, Built("""
            sine(freq: 1) * 0.5 |> out.left
            saw(freq: 2) * 0.5 |> out.right
            sine(freq: 3) |> out.volume
            """, NodeCatalog.BuiltIn));
    }

    [Fact]
    public void A_pack_module_draws_in_the_picture_too()
    {
        var catalog = Catalog();

        Fingerprint(Built("hsv(hue: ada.echoes.wobble(rate: x)) |> out.color", catalog).CompileForVideo(catalog).Program)
            .ShouldBe(Fingerprint(Built("hsv(hue: sine(freq: x, amp: 0.25)) |> out.color", NodeCatalog.BuiltIn).CompileForVideo(NodeCatalog.BuiltIn).Program));
    }

    [Fact]
    public void Measuring_every_module_of_a_patch_holding_one_compiles_without_complaint()
    {
        var catalog = Catalog();
        var measured = Built("ada.echoes.wobble() |> out.left", catalog).CompileForMeasure(null, sound: true, catalog);

        measured.Issues.ShouldBeEmpty();
    }

    [Fact]
    public void Measuring_reads_each_output_of_a_pack_module_where_it_comes_from_inside()
    {
        var catalog = Catalog();
        var patch = Built("""
            let parts = ada.echoes.wobble(rate: 5) |> ada.echoes.split()
            parts.out_1 |> out.left
            """, catalog);
        var split = patch.Nodes.Single(n => n.TypeId == "ada.echoes.split");

        var report = Measurements.Take(patch, new MeasureOptions(1d, Modules: [split.Id]), catalog, cancel: TestContext.Current.CancellationToken);

        report.Measurements.Where(m => m.Node == split.Id).Select(m => (m.Port, Math.Round(m.Sound.Single().Max, 3)))
            .ShouldBe([(0, 0.25d), (1, 0.25d)]);
    }

    [Fact]
    public void A_pack_with_a_mistake_in_a_module_adds_nothing_and_says_where()
    {
        var (catalog, issues) = PackModules.Into(NodeCatalog.BuiltIn, """
            pack ada.broken 1.0.0
            module bad(rate = 1) = sine(nope: rate)
            """);

        catalog.Get("ada.broken.bad").ShouldBeNull();
        issues.ShouldContain(issue => issue.Line == 2 && issue.Code == IssueCode.UnknownSocket);
    }

    [Fact]
    public void A_text_that_is_not_a_pack_adds_nothing() =>
        PackModules.Into(NodeCatalog.BuiltIn, "sine() |> out.left").Issues.ShouldNotBeEmpty();

    [Fact]
    public void A_default_that_is_not_a_number_is_refused() =>
        PatchLanguage.Build("pack ada.echoes 1.0.0\nmodule tape(file = \"a.wav\") = 0", NodeCatalog.BuiltIn)
            .Issues.ShouldHaveSingleItem().Code.ShouldBe(IssueCode.ModuleDefaultNotANumber);

    /// <summary>The canvas draws the delay on the wires going back round, so the module's own outputs stay in step.</summary>
    [Fact]
    public void A_loop_round_a_pack_module_is_delayed_outside_it_and_never_between_its_outputs()
    {
        const string pack = """
            pack ada.steps 1.0.0

            module stairs(in = 0) = {
              let first = in + 1
              out first = first
              out second = first * 2
            }
            """;
        var catalog = Catalog(pack);
        var b = new PatchBuilder(catalog);
        var stairs = b.Add("ada.steps.stairs");
        var both = b.Add("math.add");
        var quieter = b.Add("math.mul", (1, 0.25f));
        var sink = b.Add(OutputModule.TypeId, (OutputModule.VolumePort, 1f));

        b.Wire(stairs, 0, both, 0).Wire(stairs, 1, both, 1).Wire(both, 0, quieter, 0).Wire(quieter, 0, stairs, 0)
            .Wire(stairs, 0, sink, OutputModule.LeftPort).Wire(stairs, 1, sink, OutputModule.RightPort);

        var program = b.Patch.CompileForAudio(catalog).Program;
        var state = new DelayState(program, GlobalConstants.SampleRate);
        var registers = program.AllocateRegisters();

        foreach (var expected in new[] { 1d, 1.75d, 2.3125d })
        {
            program.Evaluate(0d, 0d, 0d, registers, default, state);

            registers[program.OutputBase].ShouldBe(expected, 1e-6);
            registers[program.OutputBase + 1].ShouldBe(expected * 2, 1e-6);
        }
    }

    /// <summary>A range says the socket is a number, whatever the body does with it.</summary>
    [Theory]
    [InlineData("in = 0 in 0..1", "in * 1", true)]
    [InlineData("in = 0 in 0..1", "color.gain(color: in, gain: 1)", true)]
    [InlineData("in = 0 in 0..1", "in", true)]
    [InlineData("in = 0", "in * 1", false)]
    [InlineData("in = 0", "in", false)]
    public void A_color_is_narrowed_to_a_number_only_by_a_socket_with_a_range(string socket, string body, bool narrowed)
    {
        var catalog = Catalog($"pack ada.tints 1.0.0\n\nmodule same({socket}) = {body}");
        var b = new PatchBuilder(catalog);
        var color = b.Add("color.rgb", (0, 0.9f), (1, 0.3f), (2, 0.1f));
        var tint = b.Add("ada.tints.same");

        b.Wire(color, 0, tint, 0).Wire(tint, 0, b.Add(OutputModule.TypeId), OutputModule.ColorPort);

        var program = b.Patch.CompileForVideo(catalog).Program;
        var registers = program.AllocateRegisters();

        program.Evaluate(0d, 0d, 0d, registers, default);

        (registers[program.OutputBase] == registers[program.OutputBase + 2]).ShouldBe(narrowed);
    }

    [Fact]
    public void A_color_narrowed_by_a_socket_with_a_range_stays_a_number_past_a_module_switched_off()
    {
        var catalog = Catalog("pack ada.tints 1.0.0\n\nmodule same(in = 0 in 0..1) = in");
        var b = new PatchBuilder(catalog);
        var color = b.Add("color.rgb", (0, 0.9f), (1, 0.3f), (2, 0.1f));
        var tint = b.Add("ada.tints.same");
        var off = b.Add("math.mul");
        off.Off = true;

        b.Wire(color, 0, tint, 0).Wire(tint, 0, off, 0).Wire(off, 0, b.Add(OutputModule.TypeId), OutputModule.ColorPort);

        var program = b.Patch.CompileForVideo(catalog).Program;
        var registers = program.AllocateRegisters();

        program.Evaluate(0d, 0d, 0d, registers, default);

        registers[program.OutputBase].ShouldBe(registers[program.OutputBase + 2]);
    }

    /// <summary>The range the canvas shows on the module's socket, not one read somewhere inside it.</summary>
    [Fact]
    public void An_Auto_remap_fits_the_range_a_pack_modules_socket_declares()
    {
        const string pack = """
            pack ada.sweeps 1.0.0

            module sweep(rate = 1 in 0..8) = {
              out rate = rate
              out wave = sine(freq: rate)
            }
            """;
        var catalog = Catalog(pack);
        var patch = Built("math.autoremap(in: 0.5) |> ada.sweeps.sweep() |> out.left\nout.volume = 1", catalog);
        var compiled = patch.CompileForAudio(catalog);
        var registers = compiled.Program.AllocateRegisters();

        compiled.Program.Evaluate(0d, 0d, 0d, registers, default, new DelayState(compiled.Program, GlobalConstants.SampleRate));

        compiled.Issues.ShouldBeEmpty();
        registers[compiled.Program.OutputBase].ShouldBe(4d, 1e-6);
    }
}
