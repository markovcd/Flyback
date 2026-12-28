using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Language;
using Flyback.Engine.Packs;
using Shouldly;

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

    private static readonly ModuleCatalog Catalog = Read(Kit);

    private static ModuleCatalog Read(string source)
    {
        var (catalog, issues) = PackModules.Into(NodeCatalog.BuiltIn, source);

        issues.ShouldBeEmpty();

        return catalog;
    }

    private static PortSpec Socket(string module, string name) =>
        Catalog.Require("ada.kit." + module).Inputs.Single(p => p.Name == name);

    private static LanguageIssue Refused(string module)
    {
        var (_, issues) = PackModules.Into(NodeCatalog.BuiltIn, $"pack ada.kit 1.0.0\n{module}");

        return issues.ShouldHaveSingleItem();
    }

    private static Patch Built(string source, ModuleCatalog catalog)
    {
        var load = PatchLanguage.Build(source, catalog);

        load.Issues.ShouldBeEmpty(load.Report);

        return load.Patch;
    }

    private static IEnumerable<string> Ops(CompiledPatch program) => program.Ops.Select(o => o.ToString()!);

    /// <summary>The picture and the sound of <paramref name="packed"/> are op for op those of <paramref name="written"/>.</summary>
    private static void Same(string packed, string written)
    {
        var (a, b) = (Built(packed, Catalog), Built(written, NodeCatalog.BuiltIn));

        Ops(a.CompileForVideo(Catalog).Program).ShouldBe(Ops(b.CompileForVideo(NodeCatalog.BuiltIn).Program));
        Ops(a.CompileForAudio(Catalog).Program).ShouldBe(Ops(b.CompileForAudio(NodeCatalog.BuiltIn).Program));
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
        Socket("place", "x").Help.ShouldNotBeEmpty();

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
    [InlineData("module m(v = A3 + 12) = v", IssueCode.ModuleDefaultNotANumber)]
    [InlineData("module m(v = 100ms * 2) = v", IssueCode.ModuleDefaultNotANumber)]
    [InlineData("module m(v = 0.5 in 0..4 as whole) = v", IssueCode.ModuleNotWhole)]
    [InlineData("module m(v = 1 in 0..4.5 as whole) = v", IssueCode.ModuleNotWhole)]
    [InlineData("module m(v = A3 in C1..C5 as whole) = v", IssueCode.ModuleNotWhole)]
    [InlineData("module m(v = t in 0..1) = v", IssueCode.ModuleBadRange)]
    [InlineData("module m(v = color in 0..1) = v", IssueCode.ModuleBadRange)]
    [InlineData("module m(v = tint) = v", IssueCode.ModuleDefaultNotANumber)]
    [InlineData("module m(v = sine()) = v", IssueCode.ModuleDefaultNotANumber)]
    [InlineData("module m(v = t.length) = v", IssueCode.ModuleDefaultNotANumber)]
    [InlineData("module m(x = 0) = x", IssueCode.ReservedName)]
    [InlineData("module m(x = y) = x", IssueCode.ReservedName)]
    [InlineData("module m(v = t in [1, 2]) = v", IssueCode.ModuleDefaultOutsideRange)]
    [InlineData("module m(v = 1 in 0..4 as) = v", IssueCode.Syntax)]
    [InlineData("module m(v = 1 in 0..4 as notes) = v", IssueCode.Syntax)]
    [InlineData("module m(v = 1 in [1, 2] as whole) = v", IssueCode.Syntax)]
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
