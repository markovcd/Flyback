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

    private static NodeDef Tone()
    {
        var (catalog, issues) = PackModules.Into(NodeCatalog.BuiltIn, Tones);

        issues.ShouldBeEmpty();

        return catalog.Require("ada.tones.tone");
    }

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

    [Fact]
    public void Only_a_modules_inputs_carry_help() =>
        PatchLanguage.Build("def tone(freq = 1 \"In hertz.\") = sine(freq: freq)\ntone() |> out.left").Issues
            .ShouldContain(issue => issue.Code == IssueCode.Syntax && issue.Message.Contains("only a module's inputs carry help"));
}
