using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Tests.Effects;

/// <summary>
/// The Effects plugin's modules, written in the text: their sockets, settings, sound and picture
/// stay as saved patches hold them.
/// </summary>
public class EffectsModulesTests
{
    private static readonly ModuleCatalog Plugin = ShippedPlugins.Loaded.Modules;

    /// <summary>A saved patch holds a module's inputs by their place and turns them by their ranges.</summary>
    [Theory]
    [InlineData("flyback.effects.chorus", "in 0 -1..1", "rate 0.8 0.02..8 from 0.02", "depth 0.5 0..1", "mix 0.5 0..1")]
    [InlineData("flyback.effects.flanger", "in 0 -1..1", "rate 0.3 0.02..5 from 0.02", "depth 0.8 0..1", "feedback 0.5 -0.95..0.95", "mix 0.5 0..1")]
    [InlineData("flyback.effects.phaser", "in 0 -1..1", "rate 0.4 0.02..5 from 0.02", "depth 0.7 0..1", "feedback 0.4 0..0.9", "mix 0.5 0..1")]
    [InlineData("flyback.effects.echo", "in 0 -1..1", "tempo 2 0.25..8", "left 3 0.25..16", "right 2 0.25..16", "feedback 0.45 0..0.95", "mix 0.4 0..1")]
    public void The_plugins_module_has_these_inputs(string typeId, params string[] expected)
    {
        var def = Plugin.Get(typeId).ShouldNotBeNull();

        def.Inputs.ShouldAllBe(p => p.Kind == PortKind.Scalar);
        def.Inputs.Select(ShippedText.Said).ShouldBe(expected);
        def.Skin.ShouldBeOfType<ModuleSkin.Palette>().Glyph.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public void Its_echo_keeps_its_two_settings_under_its_own_name()
    {
        var settings = Plugin.Get("flyback.effects.echo").ShouldNotBeNull().Extra<SettingsExtra>().ShouldNotBeNull();

        settings.Key.ShouldBe("echo");
        settings.Fields.Cast<ExtraField.Choice>().Select(f => (f.Key, f.Fallback, string.Join(' ', f.Options.Select(o => o.Id)))).ShouldBe(
        [
            ("taps", "row", "row side"),
            ("division", "4", "1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16"),
        ]);
    }

    /// <summary>A module sounds the same from one version to the next, because saved patches are built on it.</summary>
    [Theory]
    [InlineData("flyback.effects.chorus(in: x, rate: 1.3, depth: 0.9, mix: 0.7) |> out.left", 0.15826139f, -0.5530219f, 0.49617663f, 0.34441832f, -0.48424003f, -0.2716062f)]
    [InlineData("flyback.effects.chorus(in: x).wide |> out.left", -0.47529012f, -0.59263176f, -0.03697423f, 0.17916578f, -0.1475214f, -0.20543765f)]
    [InlineData("flyback.effects.chorus(in: x, rate: 3).lfo |> out.left", 0.38268346f, 0.9238795f, -0.38268352f, -0.70710665f, 1f, 0.00039261166f)]
    [InlineData("flyback.effects.flanger(in: x, rate: 2, depth: 0.6, feedback: -0.7, mix: 0.8) |> out.left", -0.13073568f, 0.007957086f, -0.3390986f, 0.5504541f, -0.6040408f, -0.3627899f)]
    [InlineData("flyback.effects.phaser(in: x, rate: 2, depth: 0.9, feedback: 0.8, mix: 0.9) |> out.left", -0.6055418f, 0.30727348f, 0.69422966f, -0.091467224f, 0.071993336f, 0.08437898f)]
    [InlineData("flyback.effects.echo(in: x, tempo: 3, left: 2, right: 1.5, feedback: 0.6, mix: 0.5).right |> out.left", -0.15987483f, -0.24346504f, 0.045238584f, -0.15249339f, -0.4555812f, -0.033302754f)]
    [InlineData("flyback.effects.echo(in: x, tempo: 3, taps: \"side\", division: 3).right |> out.left", -0.38369957f, -0.5843161f, 0.06460719f, -0.19620742f, -0.5852803f, -0.20785418f)]
    public void It_keeps_its_sound(string text, params float[] expected)
    {
        ShippedText.ShouldSound(ShippedText.Heard(text), expected);
    }

    [Theory]
    [InlineData("flyback.effects.chorus(in: x, rate: 1.3, depth: 0.9, mix: 0.7)")]
    [InlineData("flyback.effects.chorus(in: x).wide")]
    [InlineData("flyback.effects.flanger(in: x, rate: 2, depth: 0.6, feedback: -0.7, mix: 0.8)")]
    [InlineData("flyback.effects.phaser(in: x, rate: 2, depth: 0.9, feedback: 0.8, mix: 0.9)")]
    [InlineData("flyback.effects.echo(in: x, tempo: 3, left: 2, right: 1.5, feedback: 0.6, mix: 0.5).right")]
    [InlineData("flyback.effects.echo(in: x, tempo: 3, taps: \"side\", division: 3).left")]
    public void On_the_picture_it_is_a_wire(string text)
    {
        var drawn = ShippedText.Drawn($"{text} |> out.color");

        for (var i = 0; i < drawn.Length; i++) drawn[i].ShouldBe(i / 32f - 1f, 1e-6f);
    }
}
