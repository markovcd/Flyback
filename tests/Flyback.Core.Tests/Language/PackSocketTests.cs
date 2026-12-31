using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Language;
using Flyback.Engine.Packs;
using Shouldly;
using static Flyback.Core.Tests.Language.Packs;

namespace Flyback.Core.Tests.Language;

/// <summary>What the default of a pack's input is written as says what its socket is: a number, a note, a time, the clock, a coordinate or a color.</summary>
public class PackSocketTests
{
    private const string Kit = """
        pack ada.kit 1.0.0

        module tone(pitch = A3 in 0..127, release = 100ms in 1ms..3s, voices = 4 in 1..16 as whole "How many.") =
          slew(in: note(note: pitch), rise: release, fall: release) * voices

        module plain(pitch = C4, release = 20ms) = slew(in: pitch, rise: release)

        module swept(in = t "What it runs along.", rate = 2) = (sine(in: in, freq: rate), in * 0.5)

        module place(x = x, y = y, far = radius) = (x * 2, y * 3, far)

        module tinted(tint = color "The color to dim.", by = 0.5 in 0..1) = tint * by

        module inner(in = 0) = swept() + place() + tinted()
        """;

    /// <summary>More than a socket can hold.</summary>
    private const string Huge = "100000000000000000000000000000000000000000";

    private static readonly ModuleCatalog Catalog = Packs.Catalog(Kit);

    private static PortSpec Socket(string module, string name) =>
        Catalog.Require("ada.kit." + module).Inputs.Single(p => p.Name == name);

    /// <summary>The picture and the sound of <paramref name="packed"/> are op for op those of <paramref name="written"/>.</summary>
    private static void Same(string packed, string written)
    {
        var (a, b) = (Built(packed, Catalog), Built(written, NodeCatalog.BuiltIn));

        Picture(a, Catalog).ShouldBe(Picture(b, NodeCatalog.BuiltIn));
        Sound(a, Catalog).ShouldBe(Sound(b, NodeCatalog.BuiltIn));
    }

    /// <summary>Inside the module the word is the input; everywhere else it stays the coordinate.</summary>
    [Fact]
    public void An_input_with_a_number_of_its_own_may_be_named_for_a_source()
    {
        var catalog = Packs.Catalog("pack ada.disc 1.0.0\nmodule disc(x = x, y = y, radius = 0.5 in 0..2) = hypot(x, y) - radius");

        var port = catalog.Require("ada.disc.disc").Inputs[2];

        (port.Name, port.Default, port.NormalledTo).ShouldBe(("radius", 0.5f, null));
        Picture(Built("ada.disc.disc(radius: 0.25) |> out.color", catalog), catalog)
            .ShouldBe(Picture(Built("hypot(x, y) - 0.25 |> out.color", NodeCatalog.BuiltIn), NodeCatalog.BuiltIn));
    }

    [Fact]
    public void A_note_a_time_and_a_whole_number_are_shown_as_what_they_are()
    {
        var sockets = new[] { Socket("tone", "pitch"), Socket("tone", "release"), Socket("tone", "voices") };

        sockets.Select(p => (p.Format(p.Default), p.Format(p.Min), p.Format(p.Max))).ShouldBe(
        [
            ("A3", "C-1", "G9"),
            ("100 ms", "1 ms", "3 s"),
            ("4", "1", "16"),
        ]);
        sockets.Select(p => p.Display).ShouldBe([PortDisplay.Note, PortDisplay.Duration, PortDisplay.Integer]);
        sockets.ShouldAllBe(p => p.Kind == PortKind.Scalar && p.Knee == 0f);
        sockets[2].Help.ShouldBe("How many.");
    }

    [Fact]
    public void Without_a_range_a_note_and_a_time_turn_as_a_built_in_modules_do()
    {
        Socket("plain", "pitch").ShouldBe(Sockets.Pitched("pitch", 60f) with { Help = "" });
        Socket("plain", "release").ShouldBe(Sockets.Seconds("release", (float)Math.Log10(0.02)) with { Help = "" });
    }

    [Theory]
    [InlineData("440 in 20..4000", 20f)]
    [InlineData("440 in 300..4000", 0f)]
    [InlineData("440 in 300..4000 as decades", 300f)]
    [InlineData("120 in 0..1000 as decades from 10", 10f)]
    [InlineData("3 in 0.1..16 as even", 0f)]
    public void A_range_turns_in_decades_where_it_is_wide_or_says_so(string rests, float from) =>
        Packs.Catalog($"pack ada.kit 1.0.0\nmodule m(v = {rests}) = v").Require("ada.kit.m").Inputs[0].Knee.ShouldBe(from);

    /// <summary>A wire that swings past a range is remarked on, except where a number past it still means something.</summary>
    [Theory]
    [InlineData("0 in 0..1", false)]
    [InlineData("0 in 0..1 as open", true)]
    public void An_open_range_takes_a_number_past_its_ends(string rests, bool open)
    {
        var catalog = Packs.Catalog($"pack ada.kit 1.0.0\nmodule m(phase = {rests}) = phase");
        var remarks = PatchLanguage.Build("sine(freq: 2, amp: 4) |> ada.kit.m(phase: _) |> out.left", catalog).Patch.CompileForAudio(catalog).Issues;

        catalog.Require("ada.kit.m").Inputs[0].Lenient.ShouldBe(open);
        remarks.Any(i => i.Message.Contains("phase")).ShouldBe(!open);
    }

    [Fact]
    public void A_range_read_as_any_takes_a_color_and_still_has_a_knob()
    {
        var catalog = Packs.Catalog("pack ada.kit 1.0.0\nmodule m(in = 0 in -1..1 as any) = in * 0.5");
        var def = catalog.Require("ada.kit.m");

        def.Inputs[0].Kind.ShouldBe(PortKind.Any);
        (def.Inputs[0].Min, def.Inputs[0].Max).ShouldBe((-1f, 1f));
        catalog.Turns(def, 0).ShouldBeTrue();
        Picture(Built("rgb(1, x, y) |> ada.kit.m(in: _) |> out.color", catalog), catalog)
            .ShouldBe(Picture(Built("rgb(1, x, y) * 0.5 |> out.color", NodeCatalog.BuiltIn), NodeCatalog.BuiltIn));
    }

    [Fact]
    public void An_input_may_take_the_words_its_name_has_everywhere()
    {
        var def = Packs.Catalog("pack ada.kit 1.0.0\nmodule m(freq = 1 in 0..20 as even standard, gate_length = 0.5 standard, mix = 0.5) = freq * gate_length * mix").Require("ada.kit.m");

        def.Inputs.Select(p => p.Help).ShouldBe([SocketHelp.Inputs["freq"], SocketHelp.Inputs["gate length"], ""]);
    }

    [Fact]
    public void An_underscore_in_an_inputs_name_is_a_space_where_a_person_reads_it()
    {
        var catalog = Packs.Catalog("pack ada.kit 1.0.0\nmodule m(gate_length = 0.5 in 0..1) = gate_length");
        var patch = Built("ada.kit.m(gate_length: 0.25) |> out.left", catalog);

        catalog.Require("ada.kit.m").Inputs[0].Name.ShouldBe("gate length");
        PatchPrinter.Print(patch, catalog).ShouldContain("gate_length: 0.25");
    }

    [Fact]
    public void A_patch_writes_a_note_and_a_time_on_them_and_the_body_reads_the_same() =>
        Same(
            "ada.kit.tone(pitch: C4, release: 250ms, voices: 2) |> out.left",
            "slew(in: note(note: C4), rise: 250ms, fall: 250ms) * 2 |> out.left");

    [Fact]
    public void A_bare_number_on_a_time_is_refused_in_the_patch() =>
        PatchLanguage.Build("ada.kit.tone(release: 0.25) |> out.left", Catalog).Issues.ShouldHaveSingleItem().Code.ShouldBe(IssueCode.BareDuration);

    [Fact]
    public void An_input_resting_on_the_clock_is_a_domain_with_no_knob()
    {
        var def = Catalog.Require("ada.kit.swept");

        def.Inputs[0].ShouldSatisfyAllConditions(
            p => p.NormalledTo.ShouldBe(NodeCatalog.Clock),
            p => p.Domain.ShouldBeTrue(),
            p => p.Help.ShouldBe("What it runs along."));
        Catalog.Turns(def, 0).ShouldBeFalse();
        Catalog.Unwired(def, 0).ShouldBe("reads Time t");
        PatchLanguage.Build("ada.kit.swept(in: 3) |> out.left", Catalog).Issues.ShouldHaveSingleItem().Code.ShouldBe(IssueCode.NormalledSocket);
    }

    [Theory]
    [InlineData("out_1", "sine(in: t, freq: 2)")]
    [InlineData("out_2", "t * 0.5")]
    public void Unwired_it_reads_the_clock_wherever_the_body_reads_it(string output, string written)
    {
        Same($"ada.kit.swept().{output} |> out.left", $"{written} |> out.left");
        Same($"ada.kit.swept().{output} |> out.color", $"{written} |> out.color");
    }

    [Fact]
    public void Wired_it_reads_the_wire() =>
        Same("ada.kit.swept(in: t * 3).out_2 |> out.left", "t * 3 * 0.5 |> out.left");

    [Fact]
    public void An_input_may_be_named_for_the_coordinate_it_rests_on()
    {
        Catalog.Require("ada.kit.place").Inputs.Select(p => p.NormalledTo).ShouldBe(
            [NodeCatalog.Across, NodeCatalog.Down, new PortNormal(SourceModules.CoordTypeId, 2)]);

        Same("ada.kit.place().out_1 |> out.color", "x * 2 |> out.color");
        Same("ada.kit.place().out_2 |> out.color", "y * 3 |> out.color");
        Same("ada.kit.place().out_3 |> out.color", "radius |> out.color");
        Same("ada.kit.place(x: y).out_1 |> out.color", "y * 2 |> out.color");
    }

    [Fact]
    public void However_many_are_placed_the_clock_is_read_from_one_module()
    {
        var patch = Built("ada.kit.swept().out_2 + ada.kit.swept().out_2 |> out.left", Catalog);

        PackExpansion.Expand(patch, Catalog).Patch.Nodes.Count(n => n.TypeId == SourceModules.TimeTypeId).ShouldBe(1);
    }

    [Fact]
    public void A_color_input_takes_a_color_and_has_no_knob()
    {
        var def = Catalog.Require("ada.kit.tinted");

        def.Inputs[0].Kind.ShouldBe(PortKind.Color);
        def.Inputs[0].Help.ShouldBe("The color to dim.");
        Catalog.Turns(def, 0).ShouldBeFalse();
        Catalog.Unwired(def, 0).ShouldBe("wired only");

        Same("rgb(1, x, y) |> ada.kit.tinted(tint: _) |> out.color", "rgb(1, x, y) * 0.5 |> out.color");
    }

    [Fact]
    public void An_input_is_helped_by_what_it_rests_on_rather_than_by_its_name()
    {
        var catalog = Packs.Catalog("pack ada.kit 1.0.0\nmodule m(x = x, right = y, mix = t, phase = radius) = x + right + mix + phase");
        var help = catalog.Require("ada.kit.m").Inputs.Select(p => p.Help).ToList();

        help[0].ShouldBe(SocketHelp.Inputs["x"]);
        help[1].ShouldBe(help[0]);
        help[2].ShouldBe(SocketHelp.Standard(Sockets.Domain("in"), input: true));
        help[3].ShouldBeEmpty();
    }

    [Theory]
    [InlineData("release = 100ms", "pow(10, release)", "")]
    [InlineData("release = 100ms", "release * 2", "")]
    [InlineData("release = 100ms", "slew(in: 1, rise: release)", "")]
    [InlineData("release = 100ms", "pow(10, release)", "release: 250ms")]
    [InlineData("pitch = A3", "pitch + 12", "")]
    [InlineData("pitch = A3", "sine(freq: pitch)", "")]
    [InlineData("pitch = A3", "note(note: pitch)", "pitch: C4")]
    [InlineData("pitch = A3", "pitch * 2", "pitch: 57")]
    [InlineData("steps = 4 in 1..16 as whole", "sine(freq: steps)", "steps: 3")]
    [InlineData("level = 7 % 4", "sine(freq: level)", "")]
    public void A_module_called_by_another_of_its_pack_sounds_as_it_does_placed(string input, string body, string given)
    {
        var catalog = Packs.Catalog($"pack ada.kit 1.0.0\nmodule inner({input}) = {body}\nmodule outer(a = 0) = (inner({given}), a)");

        Sound(Built($"ada.kit.outer().out_1 |> out.left", catalog), catalog)
            .ShouldBe(Sound(Built($"ada.kit.inner({given}) |> out.left", catalog), catalog));
    }

    [Fact]
    public void A_bare_number_on_a_time_is_refused_inside_the_pack_too() =>
        Refused("module inner(release = 100ms) = pow(10, release)\nmodule outer(a = 0) = inner(release: 0.1) + a").Code.ShouldBe(IssueCode.BareDuration);

    [Fact]
    public void The_clocks_other_outputs_are_read_beside_an_input_called_t()
    {
        var catalog = Packs.Catalog("pack ada.kit 1.0.0\nmodule m(t = t) = t * 2 + t.progress");

        Sound(Built("ada.kit.m(t: saw()) |> out.left", catalog), catalog)
            .ShouldBe(Sound(Built("saw() * 2 + t.progress |> out.left", NodeCatalog.BuiltIn), NodeCatalog.BuiltIn));
    }

    [Theory]
    [InlineData("slew(in: 1, rise: -100ms) |> out.left")]
    [InlineData("sine(freq: note(note: -A3)) |> out.left")]
    public void A_note_or_a_time_has_no_minus(string source) =>
        PatchLanguage.Build(source, NodeCatalog.BuiltIn).Issues.ShouldHaveSingleItem().Code.ShouldBe(IssueCode.ScaledArithmetic);

    [Fact]
    public void Inside_the_pack_a_call_that_leaves_them_out_gets_what_they_rest_on() =>
        Catalog.Get("ada.kit.inner").ShouldNotBeNull();

    [Fact]
    public void A_patch_placing_them_reads_back_as_it_was_written()
    {
        var patch = Built("ada.kit.tone(pitch: C4, release: 250ms, voices: 2) |> out.left", Catalog);
        var text = PatchPrinter.Print(patch, Catalog);

        text.ShouldContain("pitch: C4");
        text.ShouldContain("release: 250ms");
        PatchLanguage.Build(text, Catalog).Issues.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("module m(v = 100ms in 0..1) = v", IssueCode.ModuleMixedRange)]
    [InlineData("module m(v = 1 in 1ms..3s) = v", IssueCode.ModuleMixedRange)]
    [InlineData("module m(v = 100ms in 1s..3s) = v", IssueCode.ModuleDefaultOutsideRange)]
    [InlineData("module m(v = 90s) = v", IssueCode.ModuleDefaultOutsideRange)]
    [InlineData("module m(v = A3 + 12) = v", IssueCode.ScaledArithmetic)]
    [InlineData("module m(v = 100ms * 2) = v", IssueCode.ScaledArithmetic)]
    [InlineData("module m(v = -100ms) = v", IssueCode.ScaledArithmetic)]
    [InlineData("module m(v = 1 in [1, A3 + 12]) = v", IssueCode.ScaledArithmetic)]
    [InlineData("module m(v = " + Huge + ") = v", IssueCode.NumberTooLarge)]
    [InlineData("module m(v = 1 in 1.." + Huge + " as whole) = v", IssueCode.NumberTooLarge)]
    [InlineData("module m(v = 0.5 in 0..4 as whole) = v", IssueCode.ModuleNotWhole)]
    [InlineData("module m(v = 1 in 0..4.5 as whole) = v", IssueCode.ModuleNotWhole)]
    [InlineData("module m(v = A3 in C1..C5 as whole) = v", IssueCode.ModuleNotWhole)]
    [InlineData("module m(v = t in 0..1) = v", IssueCode.ModuleBadRange)]
    [InlineData("module m(v = color in 0..1) = v", IssueCode.ModuleBadRange)]
    [InlineData("module m(v = tint) = v", IssueCode.ModuleDefaultNotANumber)]
    [InlineData("module m(v = sine()) = v", IssueCode.ModuleDefaultNotANumber)]
    [InlineData("module m(v = t.length) = v", IssueCode.ModuleDefaultNotANumber)]
    [InlineData("module m(x = y) = x", IssueCode.ReservedName)]
    [InlineData("module m(radius = t) = radius", IssueCode.ReservedName)]
    [InlineData("module m(v = t in [1, 2]) = v", IssueCode.ModuleDefaultOutsideRange)]
    [InlineData("module m(v = 1 in 0..4 as) = v", IssueCode.Syntax)]
    [InlineData("module m(v = 1 in 0..4 as notes) = v", IssueCode.Syntax)]
    [InlineData("module m(v = 1 in [1, 2] as whole) = v", IssueCode.Syntax)]
    [InlineData("module m(v = 16777216 in 16777216..16777217) = v", IssueCode.ModuleBadRange)]
    [InlineData("module m(v = 0 in -300000000000000000000000000000000000000..300000000000000000000000000000000000000) = v", IssueCode.NumberTooLarge)]
    [InlineData("module m(v = 1 standard) = v", IssueCode.ModuleNoStandard)]
    [InlineData("module m(mix = 1 in [1, 2] standard) = mix", IssueCode.ModuleNoStandard)]
    [InlineData("module m(mix = \"\" in [\"\", \"b\"]) = 1", IssueCode.ModuleBadChoices)]
    [InlineData("module m(mix = \" \" in [\" \", \"b\"]) = 1", IssueCode.ModuleBadChoices)]
    [InlineData("module m(v = 1 in 0..4 as decades) = v", IssueCode.ModuleBadDecades)]
    [InlineData("module m(v = 1 in -4..4 as decades from 1) = v", IssueCode.ModuleBadDecades)]
    [InlineData("module m(v = 1 in 0..4 as decades from 4) = v", IssueCode.ModuleBadDecades)]
    [InlineData("module m(v = 1 in 0..4 as decades from x) = v", IssueCode.ModuleBadDecades)]
    [InlineData("module m(v = 1 in 1..4 as decades from 2) = v", IssueCode.ModuleBadDecades)]
    [InlineData("module m(v = 100ms in 1ms..3s as decades) = v", IssueCode.ModuleBadDecades)]
    [InlineData("module m(v = A3 in C1..C5 as decades) = v", IssueCode.ModuleBadDecades)]
    [InlineData("module m(v = 1 in 0..4 as even from 2) = v", IssueCode.Syntax)]
    public void An_input_that_says_two_things_or_nothing_is_refused_where_it_is_written(string module, string code)
    {
        var issue = Refused(module);

        issue.Code.ShouldBe(code);
        issue.Line.ShouldBe(2);
    }

    [Theory]
    [InlineData("def m(v = 1 in 0..4 as whole) = v", IssueCode.Syntax)]
    [InlineData("def m(v = t) = v", IssueCode.DefaultNotAValue)]
    [InlineData("def m(x = x) = x", IssueCode.ReservedName)]
    public void A_def_has_no_sockets_to_say_it_of(string def, string code) =>
        PatchLanguage.Build(def, NodeCatalog.BuiltIn).Issues.ShouldContain(i => i.Code == code);
}
