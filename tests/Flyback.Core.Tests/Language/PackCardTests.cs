using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Flyback.Engine.Language;
using Flyback.Engine.Packs;
using Shouldly;

namespace Flyback.Core.Tests.Language;

/// <summary>What a pack's module says of itself in the module list and on the canvas.</summary>
public class PackCardTests
{
    private const string Tones = """
        pack ada.tones 1.0.0

        /// A tone at one of two heights.
        /// category: Oscillators
        /// glyph: M3,3 L21,21
        module tone(
          freq = 220 in 20..2000 "In hertz: how high it is.",
          level = 0.5 in 0..1,
          steps_up = 1 in [1, 2] "How many octaves up."
        ) = sine(freq: freq * steps_up, amp: level)
        """;

    private static NodeDef Tone() => Packs.Catalog(Tones).Require("ada.tones.tone");

    [Fact]
    public void A_text_after_an_input_says_what_it_is_for() =>
        Tone().Inputs.Select(p => (p.Name, p.Help)).ShouldBe([("freq", "In hertz: how high it is."), ("level", "")]);

    [Fact]
    public void A_text_after_a_setting_says_what_it_decides()
    {
        var setting = Tone().Extra<SettingsExtra>().ShouldNotBeNull().Fields.ShouldHaveSingleItem();

        setting.Label.ShouldBe("steps up");
        setting.Help.ShouldBe("How many octaves up.");
    }

    [Fact]
    public void A_range_reaching_a_hundred_times_its_low_end_is_swept_in_decades() =>
        Tone().Inputs.Select(p => p.Knee).ShouldBe([20f, 0f]);

    [Fact]
    public void Its_glyph_is_drawn_in_its_categorys_color()
    {
        var skin = Tone().Skin.ShouldBeOfType<ModuleSkin.Palette>();

        skin.Glyph.ShouldBe("M3,3 L21,21");
        skin.Accent.ShouldBe(CategoryAccents.Of(ModuleCategories.Oscillators));
    }

    [Fact]
    public void A_glyph_too_long_to_draw_on_every_frame_is_refused()
    {
        var glyph = string.Concat(Enumerable.Repeat("L1,1 ", 500));

        PackModules.Into(NodeCatalog.BuiltIn, $"pack ada.tones 1.0.0\n/// glyph: M0,0 {glyph}\nmodule tone(freq = 1) = sine(freq: freq)").Issues
            .ShouldHaveSingleItem().Code.ShouldBe(IssueCode.ModuleGlyphTooLong);
    }

    [Theory]
    [InlineData("\"row\" in [\"row\", \"cross_over\"]", "Row", "Cross over")]
    [InlineData("\"a\" in [\"a\", \"A\"]", "a", "A")]
    [InlineData("\"a b\" in [\"a b\", \"a_b\"]", "a b", "a_b")]
    public void A_settings_choices_read_as_words_that_tell_them_apart(string rests, params string[] labels)
    {
        var field = Packs.Catalog($"pack ada.tones 1.0.0\nmodule tone(kind = {rests}, freq = 1) = sine(freq: freq)").Require("ada.tones.tone")
            .Extra<SettingsExtra>().ShouldNotBeNull().Fields.ShouldHaveSingleItem().ShouldBeOfType<ExtraField.Choice>();

        field.Options.Select(o => o.Name).ShouldBe(labels);
    }

    [Fact]
    public void A_name_too_long_for_a_card_is_refused() =>
        PackModules.Into(NodeCatalog.BuiltIn, $"pack ada.tones 1.0.0\n/// name: {new string('a', 61)}\nmodule tone(freq = 1) = sine(freq: freq)").Issues
            .ShouldHaveSingleItem().Code.ShouldBe(IssueCode.ModuleNameTooLong);

    /// <summary>A plugin's own text is held to the card an installed pack's is.</summary>
    [Theory]
    [InlineData("only: speakers")]
    [InlineData("name: a name far longer than any card on the canvas could ever have the room for")]
    public void A_plugin_whose_text_has_a_card_a_pack_may_not_does_not_load(string card) =>
        Should.Throw<InvalidOperationException>(() => PackModules.Shipped($"pack ada.tones 1.0.0\n/// {card}\nmodule tone(freq = 1) = sine(freq: freq)", "ada.tones.fbks"))
            .Message.ShouldContain("line 3");

    [Fact]
    public void A_card_may_call_it_something_a_name_in_the_text_cannot()
    {
        var def = Packs.Catalog("pack ada.tones 1.0.0\n/// Two sines.\n/// name: FM · category: Oscillators\nmodule fm(freq = 1) = sine(freq: freq)").Require("ada.tones.fm");

        (def.Name, def.Category, def.Description).ShouldBe(("FM", ModuleCategories.Oscillators, "Two sines."));
    }

    [Theory]
    [InlineData("", ModuleSinks.Both)]
    [InlineData("/// only: sound\n", ModuleSinks.Audio)]
    [InlineData("/// category: Timing · only: picture\n", ModuleSinks.Video)]
    public void A_card_may_say_it_is_only_for_the_sound_or_the_picture(string line, ModuleSinks sinks) =>
        Packs.Catalog($"pack ada.tones 1.0.0\n{line}module tone(freq = 1) = sine(freq: freq)").Require("ada.tones.tone").Sinks.ShouldBe(sinks);

    [Fact]
    public void A_card_that_is_only_for_something_else_is_refused_by_its_module()
    {
        var issue = PackModules.Into(NodeCatalog.BuiltIn, "pack ada.tones 1.0.0\n/// only: speakers\nmodule tone(freq = 1) = sine(freq: freq)").Issues.ShouldHaveSingleItem();

        (issue.Code, issue.Line).ShouldBe((IssueCode.ModuleBadSink, 3));
        issue.Message.ShouldContain("only: sound");
    }

    [Fact]
    public void Only_a_modules_inputs_carry_help() =>
        PatchLanguage.Build("def tone(freq = 1 \"In hertz.\") = sine(freq: freq)\ntone() |> out.left").Issues
            .ShouldContain(issue => issue.Code == IssueCode.Syntax && issue.Message.Contains("only a module's inputs carry help"));
}
