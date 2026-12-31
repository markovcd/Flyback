using Flyback.Core.Graph;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Tests.Voice;

/// <summary>
/// The Voice plugin's modules, written in the text: their sockets and sound stay as saved
/// patches hold them.
/// </summary>
public class VoiceModulesTests
{
    private static readonly ModuleCatalog Plugin = ShippedPlugins.Loaded.Modules;

    /// <summary>A saved patch holds a module's inputs by their place and turns them by their ranges.</summary>
    [Theory]
    [InlineData("flyback.voice.osc", "in follows the clock", "freq 1 0..20000 from 0.02", "detune 0.3 0..1", "mix 0.75 0..1", "phase 0 0..1", "amp 1 0..2", "bias 0 -2..2")]
    [InlineData("flyback.voice.fold", "in 0 -1..1", "drive 1 0..8", "bias 0 -2..2")]
    [InlineData("flyback.voice.crush", "in 0 -1..1", "bits 8 1..16", "rate 8000 50..48000 from 50")]
    [InlineData("flyback.voice.decay", "trigger 0 0..1", "attack -3 -4..1.5", "decay -0.7 -4..1.5", "curve 0.6 0..1")]
    [InlineData("flyback.voice.euclid", "in follows the clock", "rate 4 0..32", "steps 8 1..32", "hits 3 0..32", "rotate 0 0..32", "gate length 0.5 0..1", "curve 3 0.1..16")]
    [InlineData("flyback.voice.stroke", "in follows the clock", "rate 1 0..32", "offset 0 0..1", "curve 3 0.1..16")]
    [InlineData("flyback.voice.fade", "in 1 -1..1", "level 0 0..1", "from 0 0..1", "to 1 0..1")]
    [InlineData("flyback.voice.wander", "in follows the clock", "rate 0.1 0..8", "seed 0 0..16", "low 0 -4..4", "high 1 -4..4")]
    [InlineData("flyback.voice.drum", "in follows the clock", "level 1 0..1", "pitch 50 20..400 from 20", "sweep 120 0..1000 from 10", "bend 4 0.5..8", "drive 2 0..16")]
    [InlineData("flyback.voice.bell", "in follows the clock", "freq 440 20..4000 from 20", "level 1 0..1", "ratio 2.76 0.25..16", "index 0.3 0..2")]
    [InlineData("flyback.voice.fm", "in follows the clock", "freq 440 20..4000 from 20", "level 1 0..1", "tone 1 0..2", "ratio2 1 0.25..16", "ratio3 2 0.25..16", "ratio4 3 0.25..16", "index2 0.4 0..2", "index3 0.2 0..2", "index4 0 0..2")]
    [InlineData("flyback.voice.hiss", "in follows the clock", "level 1 0..1", "cutoff 8000 20..12000 from 20", "resonance 0.2 0..1", "gain 1 0..4", "seed 0 0..16")]
    public void It_has_these_inputs(string typeId, params string[] expected) =>
        Plugin.Get(typeId).ShouldNotBeNull().Inputs.Select(ShippedText.Said).ShouldBe(expected);

    /// <summary>A module sounds the same from one version to the next, because saved patches are built on it.</summary>
    [Theory]
    [InlineData("flyback.voice.osc(freq: 110, detune: 0.7, mix: 0.6) |> out.left", -0.19963688f, 0.23917958f, -0.009683093f, -0.2777815f, -0.106662855f, 0.17285478f)]
    [InlineData("flyback.voice.osc(freq: 110, detune: 0.7).wide |> out.left", -0.081540234f, 0.13989767f, -0.039880253f, -0.29195827f, -0.20904157f, 0.1719337f)]
    [InlineData("flyback.voice.fold(in: x, drive: 5, bias: 0.3) |> out.left", 0.8974965f, -0.5693007f, 0.8383933f, -0.4461704f, -0.59405184f, 0.93203646f)]
    [InlineData("flyback.voice.crush(in: x, bits: 5, rate: 3000) |> out.left", 0.9375f, 0.5f, 0.25f, -0.375f, -1f, -0.3125f)]
    [InlineData("flyback.voice.decay(trigger: square(freq: 3), attack: 20ms, decay: 300ms, curve: 0.4) |> out.left", 0f, 0f, 0.99405134f, 0.38771394f, 0.040722374f, 0f)]
    [InlineData("flyback.voice.euclid(rate: 9, steps: 13, hits: 5, rotate: 2).stroke |> out.left", 0f, 0f, 0.030517578f, 0f, 0f, 0.12514068f)]
    [InlineData("flyback.voice.stroke(rate: 5, offset: 0.3, curve: 2) |> out.left", 0.35501733f, 0.03210069f, 0.58140624f, 0.058402773f, 0.38027775f, 0.040041674f)]
    [InlineData("flyback.voice.fade(in: x, level: t, from: 0.1, to: 0.4) |> out.left", -0f, -0.00055835774f, 0.022137059f, -0.26063916f, -0.97881037f, 0.1535927f)]
    [InlineData("flyback.voice.wander(rate: 30, seed: 4, low: -1, high: 2) |> out.left", -0.10846816f, 0.9175263f, 1.1071197f, -0.3137014f, -0.6821499f, 1.01878f)]
    [InlineData("flyback.voice.drum(level: flyback.voice.stroke(rate: 5), pitch: 60, sweep: 300, bend: 2, drive: 5) |> out.left", -0.891618f, -0.42396432f, -0.0013305248f, -0.13579902f, 0.692706f, -0.40211597f)]
    [InlineData("flyback.voice.bell(level: flyback.voice.stroke(rate: 5), freq: 330) |> out.left", -0.6039353f, 0.08832556f, -0.00017271191f, 0.15428193f, -9.18366E-06f, 0.014611736f)]
    [InlineData("flyback.voice.fm(level: flyback.voice.stroke(rate: 5), freq: 200, index4: 0.7, algorithm: \"branch\") |> out.left", -0.17979196f, -0.10853341f, -2.1343427E-11f, 0.121905655f, 0.15977247f, -0.007023982f)]
    [InlineData("flyback.voice.hiss(level: flyback.voice.stroke(rate: 5), cutoff: 3000, seed: 3, noise: \"white\", band: \"band\") |> out.left", 0.18346144f, -0.021730784f, -1.8154338E-05f, -0.03292497f, 0.08697639f, -0.010612124f)]
    [InlineData("flyback.voice.hiss(level: flyback.voice.stroke(rate: 5), cutoff: 3000, seed: 3, noise: \"pink\", band: \"low\") |> out.left", -0.08746636f, 0.010278994f, -4.8773236E-05f, 0.064079836f, -0.50042814f, -0.0051687197f)]
    public void It_keeps_its_sound(string text, params float[] expected) =>
        ShippedText.ShouldSound(ShippedText.Heard(text), expected);

    [Fact]
    public void Those_that_want_a_memory_are_for_the_sound_only() =>
        Plugin.All.Where(d => d.TypeId.StartsWith("flyback.voice.", StringComparison.Ordinal) && d.Sinks == ModuleSinks.Audio).Select(d => d.TypeId)
            .ShouldBe(["flyback.voice.decay", "flyback.voice.hiss"], ignoreOrder: true);
}
