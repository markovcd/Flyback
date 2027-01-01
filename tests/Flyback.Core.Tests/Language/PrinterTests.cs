using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Flyback.Engine.Compile;
using Flyback.Engine.Graph;
using Flyback.Engine.Language;
using Shouldly;

namespace Flyback.Core.Tests.Language;

/// <summary>
/// Printing a patch, and reading back what was printed.
/// </summary>
/// <remarks>
/// The round trip is the whole specification of this thing. A printed patch is
/// not the same file — ids are new and the layout is redone — so what has to
/// hold is that it is the same *instrument*: print it, build it, and the two
/// compile to the same program, opcode for opcode and register for register.
/// Every preset in the box is held to that.
/// </remarks>
public class PrinterTests
{
    public static TheoryData<string> Names => [.. Presets.All.Select(p => p.Name)];

    private static Patch Preset(string name) =>
        Presets.All.Single(p => p.Name == name).Build(NodeCatalog.BuiltIn);

    private static Patch Reread(Patch patch, out string source)
    {
        source = PatchPrinter.Print(patch, NodeCatalog.BuiltIn);

        var load = PatchLanguage.Build(source, NodeCatalog.BuiltIn);

        load.Issues.ShouldBeEmpty($"{load.Report}{Environment.NewLine}--- printed ---{Environment.NewLine}{source}");

        return load.Patch;
    }

    /// <summary>What a program is, for comparing two of them.</summary>
    private static IEnumerable<(OpCode, int, int, int, int, float)> Fingerprint(CompiledPatch program) =>
        program.Ops.Select(o => (o.Code, o.Out, o.A, o.B, o.C, o.K));

    /// <summary>Builds the source, prints what it built, and holds the printing to the same sound.</summary>
    private static void ReadsBackAsTheSameInstrument(string source)
    {
        var load = PatchLanguage.Build(source, NodeCatalog.BuiltIn);
        load.Issues.ShouldBeEmpty(load.Report);

        var again = Reread(load.Patch, out var printed);

        Fingerprint(again.CompileForAudio(NodeCatalog.BuiltIn).Program)
            .ShouldBe(Fingerprint(load.Patch.CompileForAudio(NodeCatalog.BuiltIn).Program), printed);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void A_printed_preset_reads_back_as_the_same_instrument(string name)
    {
        var original = Preset(name);
        var again = Reread(original, out var source);

        Fingerprint(again.CompileForVideo(NodeCatalog.BuiltIn).Program)
            .ShouldBe(Fingerprint(original.CompileForVideo(NodeCatalog.BuiltIn).Program),
                $"{name}: the picture{Environment.NewLine}{source}");

        Fingerprint(again.CompileForAudio(NodeCatalog.BuiltIn).Program)
            .ShouldBe(Fingerprint(original.CompileForAudio(NodeCatalog.BuiltIn).Program),
                $"{name}: the sound{Environment.NewLine}{source}");
    }

    /// <summary>
    /// Printing twice gives the same text, which is what makes a diff between
    /// two patches mean something rather than being mostly noise.
    /// </summary>
    [Theory]
    [MemberData(nameof(Names))]
    public void Printing_is_the_same_text_every_time(string name)
    {
        var patch = Preset(name);

        PatchPrinter.Print(patch, NodeCatalog.BuiltIn)
            .ShouldBe(PatchPrinter.Print(patch, NodeCatalog.BuiltIn));
    }

    /// <summary>A patch that has been through the language once does not drift on a second pass.</summary>
    /// <remarks>
    /// From the first pass on rather than from the preset: a printing drops the
    /// boxes, and Expressions either side of a box's edge that the preset kept
    /// apart fold together when the text is read (ADR-0109).
    /// </remarks>
    [Theory]
    [MemberData(nameof(Names))]
    public void A_second_trip_changes_nothing(string name)
    {
        var once = Reread(Preset(name), out _);
        var twice = Reread(once, out var first);
        _ = Reread(twice, out var second);

        second.ShouldBe(first);
    }

    /// <summary>
    /// Coordinates' fifth output is a word like its other four. Printed as one of
    /// them instead, it would read back as a different wire and a different sound.
    /// </summary>
    [Fact]
    public void Aspect_prints_as_the_word_it_was_written_as()
    {
        var load = PatchLanguage.Build("sine(freq: 220) * aspect |> out.left", NodeCatalog.BuiltIn);
        load.Issues.ShouldBeEmpty(load.Report);

        var again = Reread(load.Patch, out var source);

        source.ShouldContain("aspect");
        Fingerprint(again.CompileForAudio(NodeCatalog.BuiltIn).Program)
            .ShouldBe(Fingerprint(load.Patch.CompileForAudio(NodeCatalog.BuiltIn).Program), source);
    }

    // --- what it writes -------------------------------------------------------

    [Fact]
    public void The_clock_and_the_coordinates_are_written_as_the_words_for_them()
    {
        var source = PatchPrinter.Print(Preset("Plasma"), NodeCatalog.BuiltIn);

        source.ShouldContain("x |>");
        source.ShouldContain("phase: t * 0.11");
        source.ShouldNotContain("coord(");
        source.ShouldNotContain("time(");
    }

    [Fact]
    public void A_knob_left_at_its_default_is_not_written() =>
        PatchPrinter.Print(Preset("Kaleidoscope"), NodeCatalog.BuiltIn)
            .ShouldNotContain("phase:");

    /// <summary>
    /// A number or a panel knob saved under an input that carries an earlier one is never read, so a printing
    /// leaves it out rather than write what the text refuses.
    /// </summary>
    [Fact]
    public void What_is_stored_under_an_input_that_carries_another_is_not_written()
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var output = b.Add(OutputModule.TypeId, 400, 0, (OutputModule.RightPort, 0.3f));
        var chord = b.Add(ChordModules.AutoChordTypeId, 200, 0);

        b.Wire(chord, 0, output, OutputModule.LeftPort);

        var knob = b.Patch.AddControl("Side");
        ControlMap.Link(chord, 2, new ControlLink(knob.Id, 0f, 1f));

        var again = Reread(b.Patch, out var printed);

        printed.ShouldNotContain("right");
        printed.ShouldNotContain("note");
        Fingerprint(again.CompileForAudio(NodeCatalog.BuiltIn).Program)
            .ShouldBe(Fingerprint(b.Patch.CompileForAudio(NodeCatalog.BuiltIn).Program));
    }

    /// <summary>A name somebody chose is worth keeping, and it comes back as the binding.</summary>
    [Fact]
    public void A_named_module_keeps_its_name()
    {
        var patch = new Patch();
        patch.EnsureOutput(NodeCatalog.BuiltIn);

        var sine = NodeInstance.Create(NodeCatalog.BuiltIn.Require("osc.sine"), 0, 0);
        sine.Rename(NodeCatalog.BuiltIn.Require("osc.sine"), "carrier");

        patch.Nodes.Add(sine);
        patch.Connect(sine.Id, 0, patch.Output.Id, OutputModule.LeftPort);

        PatchPrinter.Print(patch, NodeCatalog.BuiltIn).ShouldContain("let carrier = sine(");
    }

    /// <summary>
    /// A sum's type says nothing of what it is for, so an unnamed one is named
    /// after the socket it drives, and after the module too where there is one.
    /// </summary>
    [Theory]
    [InlineData("sine(freq: pitch) + saw(freq: pitch)", "let freq = x * 200 + 300")]
    [InlineData("sine(freq: pitch) + sine(freq: pitch)", "let sine_freq = x * 200 + 300")]
    [InlineData("sine(freq: pitch, amp: pitch)", "let expression = x * 200 + 300")]
    public void Unnamed_arithmetic_is_named_after_what_it_drives(string played, string line)
    {
        var patch = PatchLanguage.Build($"let pitch = x * 200 + 300\n{played} |> out.left", NodeCatalog.BuiltIn).Patch;

        foreach (var node in patch.Nodes) node.Rename(NodeCatalog.BuiltIn.Require(node.TypeId), null);

        var printed = PatchPrinter.Print(patch, NodeCatalog.BuiltIn);

        printed.ShouldContain(line);
        PatchLanguage.Build(printed, NodeCatalog.BuiltIn).Issues.ShouldBeEmpty();
    }

    /// <summary>
    /// A module called something that reads as a pitch cannot be written as a
    /// name, however good it looks on the canvas.
    /// </summary>
    [Fact]
    public void A_name_that_would_read_as_a_note_is_not_used()
    {
        var patch = new Patch();
        patch.EnsureOutput(NodeCatalog.BuiltIn);

        var def = NodeCatalog.BuiltIn.Require("osc.sine");
        var sine = NodeInstance.Create(def, 0, 0);

        sine.Rename(def, "A3");
        patch.Nodes.Add(sine);

        patch.Connect(sine.Id, 0, patch.Output.Id, OutputModule.LeftPort);
        patch.Connect(sine.Id, 0, patch.Output.Id, OutputModule.RightPort);

        var source = PatchPrinter.Print(patch, NodeCatalog.BuiltIn);

        source.ShouldNotContain("let A3 =");
        PatchLanguage.Build(source, NodeCatalog.BuiltIn).Issues.ShouldBeEmpty();
    }

    /// <summary>The two ambiguous short names and the one that reads as a socket are written in full.</summary>
    [Fact]
    public void An_ambiguous_name_is_written_in_full()
    {
        var patch = new Patch();
        patch.EnsureOutput(NodeCatalog.BuiltIn);

        var hsv = NodeInstance.Create(NodeCatalog.BuiltIn.Require("color.hsv"), 0, 0);

        patch.Nodes.Add(hsv);
        patch.Connect(hsv.Id, 0, patch.Output.Id, OutputModule.ColorPort);

        PatchPrinter.Print(patch, NodeCatalog.BuiltIn).ShouldContain("color.hsv(");
    }

    /// <summary>A duration comes back as the time it means, not as the decade it is stored on.</summary>
    [Fact]
    public void A_duration_is_written_as_a_time() =>
        PatchPrinter.Print(Preset("Two channels"), NodeCatalog.BuiltIn).ShouldContain("ms");

    [Fact]
    public void A_sequence_comes_back_as_a_step_block() =>
        PatchPrinter.Print(Preset("Sequence"), NodeCatalog.BuiltIn).ShouldContain("[ A3 C4 D4 E4 G4 E4 D4 C4 ]");

    [Fact]
    public void A_scale_comes_back_as_its_pitch_classes() =>
        PatchPrinter.Print(Preset("In key"), NodeCatalog.BuiltIn).ShouldContain("[ C D E G A ]");

    /// <summary>The one wire that runs backwards, which no pipeline can say.</summary>
    [Fact]
    public void A_cycle_comes_back_as_a_back_wire()
    {
        var source = PatchPrinter.Print(Preset("Loop"), NodeCatalog.BuiltIn);

        source.ShouldContain(" <- ");
    }

    /// <summary>
    /// The file a player names, which no preset in the box sets — so nothing
    /// else here would have noticed it going missing.
    /// </summary>
    [Fact]
    public void A_file_a_module_names_comes_back_with_it()
    {
        var patch = new Patch();
        patch.EnsureOutput(NodeCatalog.BuiltIn);

        var def = NodeCatalog.BuiltIn.Require(SourceModules.SampleTypeId);
        var clip = NodeInstance.Create(def, 0, 0);

        SampleExtra.Set(clip, "drums.wav");
        patch.Nodes.Add(clip);
        patch.Connect(clip.Id, 0, patch.Output.Id, OutputModule.LeftPort);

        var source = PatchPrinter.Print(patch, NodeCatalog.BuiltIn);

        source.ShouldContain("""sample("drums.wav")""");

        var again = PatchLanguage.Build(source, NodeCatalog.BuiltIn);

        again.Issues.ShouldBeEmpty(again.Report);
        SampleExtra.Of(again.Patch.Nodes.Single(n => n.TypeId == SourceModules.SampleTypeId))
            .ShouldBe("drums.wav");
    }

    /// <summary>
    /// A MIDI File's path and its voice and channel, which are three things the text
    /// has to hold between them.
    /// </summary>
    [Fact]
    public void A_midi_file_comes_back_with_its_path_voice_and_channel()
    {
        var patch = new Patch();
        patch.EnsureOutput(NodeCatalog.BuiltIn);

        var def = NodeCatalog.BuiltIn.Require(MidiModules.MidiFileTypeId);
        var song = NodeInstance.Create(def, 0, 0);

        MidiFileExtra.Set(song, "tunes/riff.mid");
        song.SetState(MidiLineExtra.Name, new System.Text.Json.Nodes.JsonObject { ["voice"] = 2, ["channel"] = 3 });
        patch.Nodes.Add(song);
        patch.Connect(song.Id, 1, patch.Output.Id, OutputModule.LeftPort);

        var source = PatchPrinter.Print(patch, NodeCatalog.BuiltIn);

        source.ShouldContain("tunes/riff.mid");

        var again = PatchLanguage.Build(source, NodeCatalog.BuiltIn);

        again.Issues.ShouldBeEmpty(again.Report);

        var back = again.Patch.Nodes.Single(n => n.TypeId == MidiModules.MidiFileTypeId);

        MidiFileExtra.Of(back).ShouldBe("tunes/riff.mid");
        MidiLineExtra.Voice(back).ShouldBe(2);
        MidiLineExtra.Channel(back).ShouldBe(3);
    }

    /// <summary>
    /// A module with no <c>in</c> is piped on the socket its chain arrives at,
    /// wherever that sits, and the names and coordinates go in the brackets.
    /// Piped on its first socket, the chain would be lifted out as a binding
    /// and a coordinate would stand at the head of the line.
    /// </summary>
    [Fact]
    public void The_chain_is_the_line_and_the_rest_is_arguments()
    {
        var built = PatchLanguage.Build(
            "t |> fract() |> rings(freq: _) |> color.hsv(hue: x, saturation: _, value: y) |> out.color",
            NodeCatalog.BuiltIn).Patch;

        var again = Reread(built, out var source);

        source.ShouldContain("|> color.hsv(hue: x, saturation: _, value: y)");
        source.ShouldNotContain("let ");
        Fingerprint(again.CompileForVideo(NodeCatalog.BuiltIn).Program)
            .ShouldBe(Fingerprint(built.CompileForVideo(NodeCatalog.BuiltIn).Program));
    }

    /// <summary>
    /// A knob a hair from its default is still a different knob, and writing it
    /// nowhere would read it back as the default.
    /// </summary>
    [Fact]
    public void A_knob_a_hair_from_its_default_is_written()
    {
        var patch = new Patch();
        patch.EnsureOutput(NodeCatalog.BuiltIn);

        var sine = NodeInstance.Create(NodeCatalog.BuiltIn.Require("osc.sine"), 0, 0);
        sine.InputValues[3] = 1f - 0.00000006f;
        patch.Nodes.Add(sine);
        patch.Connect(sine.Id, 0, patch.Output.Id, OutputModule.LeftPort);

        var again = Reread(patch, out _);

        again.Nodes.Single(n => n.TypeId == "osc.sine").InputValues[3].ShouldBe(sine.InputValues[3]);
    }

    [Theory]
    [InlineData(3.3333333e-6f)]
    [InlineData(1.2345678e-7f)]
    [InlineData(1e-20f)]
    public void A_small_knob_is_written_to_a_precision_that_reads_back(float value)
    {
        var written = PatchPrinter.Knob(value, PortDisplay.Number);
        var load = PatchLanguage.Build($"sine(freq: {written}) |> out.left", NodeCatalog.BuiltIn);

        load.Issues.ShouldBeEmpty(load.Report);
        load.Patch.Nodes.Single(n => n.TypeId == "osc.sine").InputValues[1].ShouldBe(value, $"written as {written}");
    }

    [Fact]
    public void A_small_number_in_a_sum_reads_back_as_the_same_instrument() =>
        ReadsBackAsTheSameInstrument("t * 0.00000012345678 |> out.left");

    /// <summary>An Integer knob holds whatever it was set to, so it is written unrounded.</summary>
    [Fact]
    public void A_fractional_integer_knob_reads_back_as_the_same_instrument() =>
        ReadsBackAsTheSameInstrument("noise(seed: 2.5).white |> out.left");

    /// <summary>A note below the lowest octave the lexer reads is written as a number.</summary>
    [Fact]
    public void A_note_knob_below_the_named_octaves_reads_back_as_the_same_instrument() =>
        ReadsBackAsTheSameInstrument("audio.note(note: -990) |> out.left");

    [Fact]
    public void A_step_below_the_named_octaves_reads_back_as_the_same_instrument() =>
        ReadsBackAsTheSameInstrument("let n = notes() [ -990 ]\nn |> out.left");

    /// <summary>A Note Sequencer's step between two notes is written as the number it is.</summary>
    [Fact]
    public void A_step_between_two_notes_reads_back_as_the_same_instrument() =>
        ReadsBackAsTheSameInstrument("let n = notes() [ 60.5 C4 ]\nn |> out.left");

    /// <summary>A block left out is the module's own notes, so one with nothing in it is written.</summary>
    [Theory]
    [InlineData("let n = notes() [ ]\nn |> out.left")]
    [InlineData("let n = seq.values() [ ]\nn |> out.left")]
    [InlineData("let n = quantiser(in: t) [ ]\nn |> out.left")]
    [InlineData("let n = arrangement() [ ]\nn |> out.left")]
    [InlineData("let n = song() [ ]\nn.part_1 |> out.left")]
    public void An_empty_block_reads_back_as_the_same_instrument(string source) =>
        ReadsBackAsTheSameInstrument(source);

    /// <summary>A module saved with more sockets than it has now leaves wires that go nowhere, and the compiler passes over them.</summary>
    [Theory]
    [InlineData(0, 9)]
    [InlineData(0, -1)]
    [InlineData(9, 1)]
    [InlineData(-1, 1)]
    [InlineData(0, 2)]
    public void A_wire_that_means_nothing_is_not_written(int from, int to)
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var value = b.Add("value", (0, 3f));
        var sine = b.Add("osc.sine");
        var output = b.Add(OutputModule.TypeId);
        b.Wire(b.Add("value", (0, 0.25f)), 0, sine, 2).Wire(sine, 0, output, OutputModule.LeftPort);
        var patch = b.Build();
        var before = PatchPrinter.Print(patch, NodeCatalog.BuiltIn);

        patch.Connections.Add(new Connection(value.Id, from, sine.Id, to));
        patch.Connections.Add(new Connection(Guid.NewGuid(), 0, sine.Id, 3));

        PatchPrinter.Print(patch, NodeCatalog.BuiltIn).ShouldBe(before);
        PatchPrinter.Written(patch, NodeCatalog.BuiltIn).Source.ShouldBe(before);
    }

    /// <summary>A time a file puts beyond any a literal spells is written as the nearest one, since a bare number is refused.</summary>
    [Theory]
    [InlineData(-400f)]
    [InlineData(-24f)]
    [InlineData(400f)]
    public void A_time_no_literal_spells_still_reads_back(float decades)
    {
        var b = new PatchBuilder(NodeCatalog.BuiltIn);
        var adsr = b.Add("env.adsr", (1, decades));
        b.Wire(adsr, 0, b.Add(OutputModule.TypeId), OutputModule.LeftPort);

        var back = Reread(b.Build(), out _).Nodes.Single(node => node.TypeId == "env.adsr").InputValues[1];

        back.ShouldBe(Math.Clamp(decades, -20f, 20f), 0.01f);
    }

    /// <summary>A step a file gives no length is the shortest there is, which is what plays.</summary>
    [Fact]
    public void A_step_with_no_length_is_written_as_it_plays()
    {
        var patch = PatchLanguage.Build("let n = notes() [ C4 E4 ]\nn |> out.left", NodeCatalog.BuiltIn).Patch;
        StepsExtra.Set(patch.Nodes.Single(node => node.TypeId == "seq.notes"), [new Step(60f, 0f), new Step(64f)]);

        Fingerprint(Reread(patch, out _).CompileForAudio(NodeCatalog.BuiltIn).Program)
            .ShouldBe(Fingerprint(patch.CompileForAudio(NodeCatalog.BuiltIn).Program));
    }

    [Fact]
    public void A_short_name_a_plugin_shares_is_written_in_full()
    {
        var catalog = NodeCatalog.BuiltIn.With(new ModuleProvider("acme.synth", "Acme"),
        [
            new NodeDef("acme.synth.sine", "Acme sine", "Test",
                [new PortSpec("in")],
                [new PortSpec("out")],
                (em, i) => [em.Mul(i[0], 2f)]),
        ]).Catalog;

        var load = PatchLanguage.Build("t |> acme.synth.sine() |> out.left\nosc.sine(freq: 3) |> out.right", catalog);
        load.Issues.ShouldBeEmpty(load.Report);

        var printed = PatchPrinter.Print(load.Patch, catalog);
        var again = PatchLanguage.Build(printed, catalog);

        again.Issues.ShouldBeEmpty(printed + "\n" + again.Report);
    }

    [Fact]
    public void An_empty_patch_prints_to_nothing_much() =>
        PatchLanguage.Build(PatchPrinter.Print(Preset("Empty"), NodeCatalog.BuiltIn), NodeCatalog.BuiltIn)
            .Issues.ShouldBeEmpty();
}
