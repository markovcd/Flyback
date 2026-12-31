using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Language;
using Flyback.Engine.Packs;
using Shouldly;
using static Flyback.Core.Tests.Language.Packs;

namespace Flyback.Core.Tests.Language;

/// <summary>A pack module's <c>out</c> lines: each output named, with its help.</summary>
public class PackOutputsTests
{
    private const string Split = """
        pack ada.split 1.0.0

        module split(rate = 2) = {
          let low = sine(freq: rate)
          out low "The slow one."
          out high = saw(freq: rate) "The bright one."
        }
        """;

    private static ModuleCatalog Catalog(string source = Split) => Packs.Catalog(source);

    [Fact]
    public void Each_out_line_names_an_output_and_says_what_it_gives()
    {
        var def = Catalog().Get("ada.split.split").ShouldNotBeNull();

        def.Outputs.Select(p => (p.Name, p.Help)).ShouldBe([("low", "The slow one."), ("high", "The bright one.")]);
    }

    [Fact]
    public void A_wire_takes_a_named_output_by_its_name()
    {
        var catalog = Catalog();

        Sound(Built("ada.split.split(rate: 3).high |> out.left", catalog), catalog)
            .ShouldBe(Sound(Built("saw(freq: 3) |> out.left", NodeCatalog.BuiltIn), NodeCatalog.BuiltIn));
    }

    [Fact]
    public void One_out_line_is_one_output_by_that_name()
    {
        var catalog = Catalog("pack ada.one 1.0.0\nmodule one(rate = 2) = {\n  out tone = sine(freq: rate)\n}\n");

        catalog.Get("ada.one.one").ShouldNotBeNull().Outputs.ShouldHaveSingleItem().Name.ShouldBe("tone");
        Sound(Built("ada.one.one(rate: 4).tone |> out.left", catalog), catalog)
            .ShouldBe(Sound(Built("sine(freq: 4) |> out.left", NodeCatalog.BuiltIn), NodeCatalog.BuiltIn));
    }

    [Fact]
    public void A_body_without_out_lines_keeps_the_plain_names()
    {
        var catalog = Catalog("pack ada.two 1.0.0\nmodule two(rate = 2) = {\n  (sine(freq: rate), saw(freq: rate))\n}\n");

        catalog.Get("ada.two.two").ShouldNotBeNull().Outputs.Select(p => p.Name).ShouldBe(["out 1", "out 2"]);
    }

    [Fact]
    public void An_output_may_say_the_range_it_stays_in()
    {
        var outputs = Catalog("pack ada.one 1.0.0\nmodule one(rate = 2) = {\n  let low = 0.5\n  out low in 0..1 \"Half.\"\n  out tone = sine(freq: rate) in -1..1\n  out free = rate\n}\n")
            .Require("ada.one.one").Outputs;

        outputs.Select(p => (p.Name, p.Kind, p.Min, p.Max, p.Help)).ShouldBe(
        [
            ("low", PortKind.Scalar, 0f, 1f, "Half."),
            ("tone", PortKind.Scalar, -1f, 1f, ""),
            ("free", PortKind.Any, new PortSpec("free", PortKind.Any).Min, new PortSpec("free", PortKind.Any).Max, ""),
        ]);
    }

    /// <summary>One number is the same brightness in red, green and blue.</summary>
    [Fact]
    public void An_output_with_a_range_gives_one_number_where_a_color_was_worked_out()
    {
        var catalog = Catalog("""
            pack ada.one 1.0.0
            module out_ranged(tint = color) = {
              out level = tint in 0..1
            }
            module in_ranged(tint = 0 in 0..1) = {
              out level = tint
            }
            """);

        string[] Drawn(string module) => [.. Picture(Built($"rgb(0.2, 0.4, 0.8) |> ada.one.{module}(tint: _) |> out.color", catalog), catalog).Select(op => op.ToString()!)];

        Drawn("out_ranged").ShouldBe(Drawn("in_ranged"));
        Drawn("out_ranged").Length.ShouldBeGreaterThan(Picture(Built("rgb(0.2, 0.4, 0.8) |> out.color", NodeCatalog.BuiltIn), NodeCatalog.BuiltIn).Count());
    }

    [Fact]
    public void An_output_may_say_it_gives_a_color()
    {
        var catalog = Catalog("pack ada.one 1.0.0\nmodule one(tint = color) = {\n  out dim = tint * 0.5 as color \"Half as bright.\"\n  out color = tint as color\n}\n");

        catalog.Require("ada.one.one").Outputs.Select(p => (p.Name, p.Kind, p.Help)).ShouldBe(
        [
            ("dim", PortKind.Color, "Half as bright."),
            ("color", PortKind.Color, ""),
        ]);
        Picture(Built("rgb(0.2, 0.4, 0.8) |> ada.one.one(tint: _).dim |> out.color", catalog), catalog)
            .ShouldBe(Picture(Built("rgb(0.2, 0.4, 0.8) * 0.5 |> out.color", NodeCatalog.BuiltIn), NodeCatalog.BuiltIn));
    }

    [Theory]
    [InlineData("out a = v in 1..0", IssueCode.ModuleBadRange)]
    [InlineData("out a = v in 1..1", IssueCode.ModuleBadRange)]
    [InlineData("out a = v in 1ms..1s", IssueCode.ModuleBadRange)]
    [InlineData("out a = v in 16777216..16777217", IssueCode.ModuleBadRange)]
    [InlineData("out a = v standard", IssueCode.ModuleNoStandard)]
    [InlineData("out a = v in 0..x", IssueCode.ModuleBadRange)]
    [InlineData("out a = v in [0, 1]", IssueCode.Syntax)]
    [InlineData("out a = v in 1", IssueCode.Syntax)]
    [InlineData("out a = v as", IssueCode.Syntax)]
    [InlineData("out a = v as whole", IssueCode.Syntax)]
    [InlineData("out a = v in 0..1 as color", IssueCode.Syntax)]
    public void A_range_an_output_cannot_stay_in_is_refused_on_its_line(string line, string code)
    {
        var issue = Issues($"module m(v = 1) = {{\n  {line}\n}}\n").ShouldHaveSingleItem();

        issue.Code.ShouldBe(code);
        issue.Line.ShouldBe(3);
    }

    [Fact]
    public void An_output_may_take_the_words_its_name_has_everywhere() =>
        Catalog("pack ada.one 1.0.0\nmodule one(rate = 2) = {\n  out lfo = sine(freq: rate) in -1..1 standard\n}\n")
            .Require("ada.one.one").Outputs[0].Help.ShouldBe(SocketHelp.Outputs["lfo"]);

    [Fact]
    public void Two_outputs_by_one_name_are_refused()
    {
        Issues("module m(v = 1) = {\n  out a = v\n  out a = v * 2\n}\n")
            .ShouldHaveSingleItem().Code.ShouldBe(IssueCode.ModuleDuplicateOutput);
    }

    [Fact]
    public void Only_a_module_names_its_outputs()
    {
        var load = PatchLanguage.Build("def d(v = 1) = {\n  out a = v\n}\nd() |> out.left\n", NodeCatalog.BuiltIn);

        load.Issues.ShouldContain(i => i.Code == IssueCode.Syntax && i.Message.Contains("only a module's body"));
    }

    [Fact]
    public void Nothing_follows_the_out_lines()
    {
        Issues("module m(v = 1) = {\n  out a = v\n  let b = 2\n}\n")
            .ShouldContain(i => i.Message.Contains("nothing follows them"));
    }

    [Fact]
    public void An_out_line_may_close_the_body_on_its_own_line()
    {
        var catalog = Catalog("pack ada.short 1.0.0\nmodule short(v = 1) = { out a = sine(freq: v) \"A tone.\" }\n");

        catalog.Get("ada.short.short").ShouldNotBeNull().Outputs.ShouldHaveSingleItem().Help.ShouldBe("A tone.");
    }
}
