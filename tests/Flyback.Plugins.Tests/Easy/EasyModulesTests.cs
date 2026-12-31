using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Tests.Easy;

/// <summary>
/// The Easy plugin's modules, written in the text: their settings and their sound stay as saved
/// patches hold them.
/// </summary>
public class EasyModulesTests
{
    private static readonly ModuleCatalog Plugin = ShippedPlugins.Loaded.Modules;

    /// <summary>A saved patch names the drum's settings "drum", whatever the module's own name is.</summary>
    [Theory]
    [InlineData("synth", "synth", "wave=saw filter=low lfo1_shape=sine lfo1_to=pitch lfo2_shape=triangle lfo2_to=filter")]
    [InlineData("drummer", "drum", "sound=kick rhythm=auto")]
    public void Its_settings_are_kept_where_saved_patches_have_them(string module, string key, string fallbacks)
    {
        var settings = Plugin.Get("flyback.easy." + module).ShouldNotBeNull().Extra<SettingsExtra>().ShouldNotBeNull();

        settings.Key.ShouldBe(key);
        string.Join(' ', settings.Fields.Cast<ExtraField.Choice>().Select(f => $"{f.Key}={f.Fallback}")).ShouldBe(fallbacks);
    }

    /// <summary>A module sounds the same from one version to the next, because saved patches are built on it.</summary>
    [Theory]
    [InlineData("flyback.easy.synth() |> out.left", 0.12133604f, 0.5350801f, -0.27519932f, -0.31144908f, 0.15008886f, 0.45355007f)]
    [InlineData("flyback.easy.synth(pitch: 57, wave: \"sine\", sub: 0.5, filter: \"off\") |> out.left", -0.64791113f, -0.5594445f, 0.7064623f, 0.14640851f, -0.14640781f, 0.18847679f)]
    [InlineData("flyback.easy.synth(pitch: 57, wave: \"triangle\", noise: 0.3, filter: \"band\", resonance: 0.8) |> out.left", 0.058142625f, 0.015049046f, -0.0069796713f, -0.04874279f, -0.008341167f, 0.04454517f)]
    [InlineData("flyback.easy.synth(pitch: 57, wave: \"square\", filter: \"high\", lfo1_depth: 0.6, lfo1_shape: \"random\", lfo1_to: \"filter\") |> out.left", 0.9846741f, 0.29228267f, -0.41355526f, -0.50319064f, 0.38800144f, -0.061668828f)]
    [InlineData("flyback.easy.synth(pitch: 57, wave: \"pulse\", drive: 0.8, lfo1_depth: 0.7, lfo1_shape: \"square\", lfo1_to: \"volume\") |> out.left", -0.3560666f, 0.88403916f, -0.57265383f, -0.25565937f, -0.25565937f, 0.5049258f)]
    [InlineData("flyback.easy.synth(pitch: 57, wave: \"supersaw\", octave: 1, pan: 0.3).right |> out.left", -0.22613712f, -0.082295455f, 0.02581815f, -0.19812553f, -0.13095875f, -0.05829922f)]
    [InlineData("flyback.easy.synth(pitch: 57, wave: \"organ\", lfo2_rate: 7, lfo2_depth: 0.5, lfo2_shape: \"ramp\", lfo2_to: \"pan\") |> out.left", -0.060674272f, -0.3565509f, 0.17518255f, 0.24873021f, -0.082245335f, -0.04794799f)]
    [InlineData("flyback.easy.synth(pitch: 57 + square(freq: 5) * 7, gate: square(freq: 3), glide: 0.2, lfo1_depth: 0.4) |> out.left", 0f, 0f, 0.60043436f, -0.0030173615f, 0.23595917f, 0.007662914f)]
    [InlineData("flyback.easy.synth(gate: square(freq: 3), attack: 20ms).env |> out.left", 0f, 0f, 0.99870616f, 0.83282816f, 0.43472096f, 0.10304792f)]
    [InlineData("flyback.easy.synth(lfo1_rate: 3).lfo |> out.left", 0.38268346f, 0.9238795f, -0.38268352f, -0.70710665f, 1f, 0.00039261166f)]
    [InlineData("flyback.easy.drummer(rhythm: \"sixteenths\") |> out.left", 0.31376836f, -0.21231908f, -0.69837976f, -0.5011559f, -0.5011604f, -0.5727054f)]
    [InlineData("flyback.easy.drummer(sound: \"psy kick\", rhythm: \"sixteenths\", bpm: 145) |> out.left", -0.7580826f, 1f, -0.033888433f, 0.024541052f, 0.02747921f, 0.08247075f)]
    [InlineData("flyback.easy.drummer(sound: \"snare\", rhythm: \"sixteenths\") |> out.left", 0.55429316f, -0.4238917f, -0.5764013f, -0.16247493f, -0.42443666f, -0.10523527f)]
    [InlineData("flyback.easy.drummer(sound: \"clap\", rhythm: \"sixteenths\") |> out.left", 0.037874755f, 0.10308939f, -0.24108991f, 0.25714418f, 0.0561793f, 0.1387422f)]
    [InlineData("flyback.easy.drummer(sound: \"closed hat\", swing: 0.6, rhythm: \"sixteenths\") |> out.left", -0.24719363f, 0.09933696f, -0.22929727f, -0.02284097f, -0.9237634f, 0.020213116f)]
    [InlineData("flyback.easy.drummer(sound: \"open hat\", rhythm: \"sixteenths\", drive: 0.7) |> out.left", 0.8409193f, 0.8926f, -0.4209338f, 0.23964095f, -0.7315504f, -0.3751119f)]
    [InlineData("flyback.easy.drummer(sound: \"tom\", tune: 5, rhythm: \"sixteenths\") |> out.left", -0.47628903f, 0.28286973f, -0.25626436f, -0.7658548f, -0.7658547f, -0.36677828f)]
    [InlineData("flyback.easy.drummer(sound: \"rim\", decay: 1, rhythm: \"sixteenths\") |> out.left", 0.353504f, -0.08720914f, 0.17467959f, -0.34953105f, -0.34949893f, 0.085170284f)]
    [InlineData("flyback.easy.drummer(sound: \"cowbell\", rhythm: \"sixteenths\", pan: -0.4).right |> out.left", 0.07238612f, -0.053957574f, -0.051578738f, -0.0016660938f, -0.05105142f, 0.00031559635f)]
    [InlineData("flyback.easy.drummer(rhythm: \"trigger\", trigger: square(freq: 7), velocity: 0.6) |> out.left", 0f, -0.2123288f, 0.3543364f, -0.32848358f, -0.0055477996f, -0.3013027f)]
    [InlineData("flyback.easy.drummer(bpm: 240, rhythm: \"auto\").env |> out.left", 0.9369699f, 0.7221511f, 0.5565838f, 0.87791246f, 0.59402525f, 0.45786312f)]
    [InlineData("flyback.easy.drummer(bpm: 240, rhythm: \"beats\", swing: 0.5).env |> out.left", 0.94924974f, 0.7379941f, 0.57875556f, 0.90107507f, 0.6096979f, 0.45787305f)]
    [InlineData("flyback.easy.drummer(bpm: 240, rhythm: \"backbeat\").env |> out.left", 0f, 0f, 0f, 0.87791246f, 0.59402525f, 0.45786312f)]
    [InlineData("flyback.easy.drummer(bpm: 240, rhythm: \"eighths\").env |> out.left", 0.9369699f, 0.7221511f, 0.82257754f, 0.87791246f, 0.87791246f, 0.6766778f)]
    [InlineData("flyback.easy.drummer(bpm: 240, rhythm: \"offbeats\").env |> out.left", 0f, 0f, 0.82257754f, 0.5940253f, 0.87791246f, 0.6766778f)]
    [InlineData("flyback.easy.drummer(bpm: 240, rhythm: \"tresillo\").env |> out.left", 0.9369699f, 0.7221511f, 0.99999994f, 0.7221511f, 0.87791246f, 0.6766778f)]
    [InlineData("flyback.easy.drummer(bpm: 240, rhythm: \"clave\").env |> out.left", 0.9369699f, 0.7221511f, 0.99999994f, 0.7221511f, 0.87791246f, 0.6766778f)]
    [InlineData("flyback.easy.drummer(bpm: 240, rhythm: \"bar\", decay: 1).env |> out.left", 0.9838557f, 0.9218431f, 0.8637392f, 0.79623204f, 0.7221511f, 0.67664486f)]
    public void It_keeps_its_sound(string text, params float[] expected) =>
        ShippedText.ShouldSound(ShippedText.Heard(text), expected);
}
