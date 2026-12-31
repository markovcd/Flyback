using Flyback.Core.Compile;
using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Flyback.Engine.Compile;
using Flyback.Engine.Language;
using Flyback.Engine.Packs;
using Shouldly;
using static Flyback.Core.Tests.Language.Packs;

namespace Flyback.Core.Tests.Language;

/// <summary>A pack module's socket ranges, and its choices, which are settings built one body each.</summary>
public class PackSettingsTests
{
    private const string Shapes = """
        pack ada.shapes 1.0.0

        module shaped(rate = 2 in 0.5..20, level = 0.5 in 0..1, wave = "sine" in ["sine", "saw"], loud = 1 in [1, 2]) = {
          if wave == "saw" { saw(freq: rate, amp: loud / 4) } else { sine(freq: rate, amp: loud / 4) }
        }
        """;

    private static ModuleCatalog Catalog(string source = Shapes) => Packs.Catalog(source);

    [Fact]
    public void A_range_is_how_far_the_socket_turns()
    {
        var def = Catalog().Get("ada.shapes.shaped").ShouldNotBeNull();

        def.Inputs.Select(p => (p.Name, p.Default, p.Min, p.Max)).ShouldBe([("rate", 2f, 0.5f, 20f), ("level", 0.5f, 0f, 1f)]);
    }

    [Fact]
    public void Choices_are_settings_rather_than_sockets()
    {
        var settings = Catalog().Get("ada.shapes.shaped").ShouldNotBeNull().Extra<SettingsExtra>().ShouldNotBeNull();

        settings.Fields.Cast<ExtraField.Choice>().Select(f => (f.Key, f.Fallback, string.Join(",", f.Options.Select(o => o.Id))))
            .ShouldBe([("wave", "sine", "sine,saw"), ("loud", "1", "1,2")]);
    }

    [Fact]
    public void A_module_placed_fresh_is_built_at_its_defaults()
    {
        var catalog = Catalog();

        Sound(Built("ada.shapes.shaped(rate: 5) |> out.left", catalog), catalog)
            .ShouldBe(Sound(Built("sine(freq: 5, amp: 0.25) |> out.left", NodeCatalog.BuiltIn), NodeCatalog.BuiltIn));
    }

    [Fact]
    public void Each_setting_builds_its_own_body()
    {
        var catalog = Catalog();
        var patch = Built("ada.shapes.shaped(rate: 5) |> out.left", catalog);
        var placed = patch.Nodes.Single(n => n.TypeId == "ada.shapes.shaped");

        placed.SetState(PackModules.SettingsKey, new System.Text.Json.Nodes.JsonObject { ["wave"] = "saw", ["loud"] = "2" });

        Sound(patch, catalog)
            .ShouldBe(Sound(Built("saw(freq: 5, amp: 0.5) |> out.left", NodeCatalog.BuiltIn), NodeCatalog.BuiltIn));
    }

    [Fact]
    public void The_text_picks_a_setting_by_name_as_it_does_a_plugin_module_s()
    {
        var catalog = Catalog();

        Sound(Built("ada.shapes.shaped(rate: 5, wave: \"saw\", loud: 2) |> out.left", catalog), catalog)
            .ShouldBe(Sound(Built("saw(freq: 5, amp: 0.5) |> out.left", NodeCatalog.BuiltIn), NodeCatalog.BuiltIn));
    }

    [Fact]
    public void A_setting_no_choice_names_is_built_at_its_default()
    {
        var catalog = Catalog();
        var patch = Built("ada.shapes.shaped(rate: 5) |> out.left", catalog);

        patch.Nodes.Single(n => n.TypeId == "ada.shapes.shaped")
            .SetState(PackModules.SettingsKey, new System.Text.Json.Nodes.JsonObject { ["wave"] = "square" });

        Sound(patch, catalog)
            .ShouldBe(Sound(Built("sine(freq: 5, amp: 0.25) |> out.left", NodeCatalog.BuiltIn), NodeCatalog.BuiltIn));
    }

    [Fact]
    public void A_def_called_in_the_pack_keeps_its_range_and_choices_to_itself() =>
        Built("""
            def louder(v = 1 in 0..2, how = "a" in ["a", "b"]) = v * 2
            louder(v: 0.5) |> out.left
            """, NodeCatalog.BuiltIn).Nodes.ShouldNotBeEmpty();

    [Fact]
    public void A_range_written_high_to_low_is_refused() =>
        Refused("module m(v = 1 in 2..0) = v").Code.ShouldBe(IssueCode.ModuleBadRange);

    [Fact]
    public void A_default_outside_its_range_is_refused() =>
        Refused("module m(v = 5 in 0..1) = v").Code.ShouldBe(IssueCode.ModuleDefaultOutsideRange);

    [Fact]
    public void Choices_mixing_numbers_and_texts_are_refused() =>
        Refused("module m(v = 1, how = 1 in [1, \"two\"]) = v").Code.ShouldBe(IssueCode.ModuleBadChoices);

    [Fact]
    public void A_default_that_is_none_of_the_choices_is_refused() =>
        Refused("module m(v = 1, how = 3 in [1, 2]) = v").Code.ShouldBe(IssueCode.ModuleDefaultOutsideRange);

    [Fact]
    public void Choices_combining_more_ways_than_a_module_is_built_are_refused() =>
        Refused("module m(v = 1, a = 1 in [1, 2, 3, 4, 5, 6, 7, 8], b = 1 in [1, 2, 3, 4, 5, 6, 7, 8, 9]) = v").Code.ShouldBe(IssueCode.ModuleTooManyChoices);

    /// <summary>Thirty lists of ten combine more ways than a number holds, so they are never listed out.</summary>
    [Fact]
    public void Choices_combining_more_ways_than_can_be_counted_are_refused() =>
        Refused($"module m(v = 1, {string.Join(", ", Enumerable.Range(1, 30).Select(i => $"a{i} = 1 in [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]"))}) = v").Code
            .ShouldBe(IssueCode.ModuleTooManyChoices);

    /// <summary>A plugin's module is built at the settings a patch gives it, so there is no limit on how many it has.</summary>
    [Fact]
    public void A_plugins_own_text_may_combine_any_number_of_ways()
    {
        var choices = string.Join(", ", Enumerable.Range(1, 12).Select(i => $"a{i} = 1 in [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]"));
        var catalog = Offered($"pack ada.own 1.0.0\nmodule m(v = 1, {choices}) = v * a1 * a12");

        Sound(Built("ada.own.m(v: t, a1: 3, a12: 7) |> out.left", catalog), catalog)
            .ShouldBe(Sound(Built("t * 3 * 7 |> out.left", NodeCatalog.BuiltIn), NodeCatalog.BuiltIn));
    }

    /// <summary>A plugin adds what the text cannot say, a picture among it, to a module it wrote there.</summary>
    [Fact]
    public void A_plugins_module_dressed_with_something_more_still_plays_its_body()
    {
        var catalog = Offered("pack ada.own 1.0.0\nmodule m(v = 1) = v * 2", m => m with { Name = "Dressed" });

        Sound(Built("ada.own.m(v: t) |> out.left", catalog), catalog)
            .ShouldBe(Sound(Built("t * 2 |> out.left", NodeCatalog.BuiltIn), NodeCatalog.BuiltIn));
    }

    /// <summary>The built-in modules and those a plugin writes in <paramref name="source"/>, each as <paramref name="dressed"/> leaves it.</summary>
    private static ModuleCatalog Offered(string source, Func<NodeDef, NodeDef>? dressed = null) =>
        NodeCatalog.BuiltIn.With(new ModuleProvider("ada.own", "Own"), [.. PackModules.Shipped(source, "own.fbks").Select(dressed ?? (m => m))]).Catalog;

    [Fact]
    public void A_text_default_without_choices_is_refused() =>
        Refused("module m(v = \"a\") = v").Code.ShouldBe(IssueCode.ModuleDefaultNotANumber);

    [Fact]
    public void In_without_a_default_says_how_it_is_written()
    {
        var load = PatchLanguage.Build("def m(v in 0..1) = v\nm(v: 1) |> out.left");

        load.Issues.ShouldContain(issue => issue.Code == IssueCode.Syntax);
    }

    [Fact]
    public void In_followed_by_neither_a_range_nor_a_list_says_how_it_is_written()
    {
        var load = PatchLanguage.Build("def m(v = 0 in 3) = v\nm() |> out.left");

        load.Issues.ShouldContain(issue => issue.Code == IssueCode.Syntax && issue.Message.Contains("a range or a list of choices"));
    }

    [Theory]
    [InlineData("\"hgih\"", "low, high")]
    [InlineData("3", "low, high")]
    public void A_value_that_is_none_of_its_choices_is_refused(string value, string offered)
    {
        var catalog = Catalog("pack ada.tones 1.0.0\nmodule tone(freq = 220, height = \"low\" in [\"low\", \"high\"]) = sine(freq: freq)");

        var issue = PatchLanguage.Build($"ada.tones.tone(height: {value}) |> out.left", catalog).Issues.ShouldHaveSingleItem();

        issue.Code.ShouldBe(IssueCode.UnknownChoice);
        issue.Message.ShouldContain(offered);
    }

    /// <summary>A patch saved while a setting was a number field holds a number, which may be none of the choices.</summary>
    [Theory]
    [InlineData(4d, "4")]
    [InlineData(5.2d, "4")]
    [InlineData(200d, "16")]
    [InlineData(-1d, "2")]
    public void A_saved_number_is_the_nearest_of_the_choices(double saved, string expected) =>
        new ExtraField.Choice("steps", "steps", [new("2", "2"), new("4", "4"), new("16", "16")], "4")
            .Value(System.Text.Json.Nodes.JsonValue.Create(saved)).ShouldBe(expected);

    /// <summary>A file somebody edited can hold what the module never offers.</summary>
    [Theory]
    [InlineData("16", "16")]
    [InlineData("200", "16")]
    [InlineData("-1", "2")]
    [InlineData("many", "4")]
    public void A_saved_text_is_held_to_a_choice_the_module_offers(string saved, string expected)
    {
        var catalog = Catalog("pack ada.tones 1.0.0\nmodule rows(steps = 4 in [2, 4, 16]) = steps");
        var patch = PatchLanguage.Build("let r = ada.tones.rows()\nr |> out.left\nout.volume = 1", catalog).Patch;

        patch.Nodes.Single(n => n.TypeId == "ada.tones.rows").State!["pack"]!["steps"] = saved;

        var program = patch.CompileForAudio(catalog).Program;
        var registers = program.AllocateRegisters();

        program.Evaluate(0d, 0d, 0d, registers, default);
        registers[program.OutputBase].ShouldBe(double.Parse(expected, System.Globalization.CultureInfo.InvariantCulture));
    }
}
