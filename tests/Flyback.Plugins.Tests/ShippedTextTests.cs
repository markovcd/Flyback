using Flyback.Core.Graph;
using Flyback.Engine.Packs;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Tests;

/// <summary>The modules shipped plugins write in the text, held to the same text read as an installed pack.</summary>
public class ShippedTextTests
{
    private static readonly ModuleCatalog Plugins = ShippedPlugins.Loaded.Modules;

    private static NodeDef[] Written(string plugin, string id) =>
        [.. ShippedText.Pack(plugin, id + ".fbks").All.Where(d => d.TypeId.StartsWith(id + ".", StringComparison.Ordinal))];

    [Theory]
    [InlineData("Effects", "flyback.effects", 4)]
    [InlineData("Voice", "flyback.voice", 12)]
    public void Read_as_a_pack_it_offers_the_plugins_modules_by_the_same_ids_with_the_same_sockets(string plugin, string id, int count)
    {
        var written = Written(plugin, id);

        written.Length.ShouldBe(count);

        foreach (var pack in written)
        {
            var shipped = Plugins.Get(pack.TypeId).ShouldNotBeNull();

            (pack.Name, pack.Category, pack.Sinks).ShouldBe((shipped.Name, shipped.Category, shipped.Sinks));
            pack.Inputs.ShouldBe(shipped.Inputs);
            pack.Outputs.ShouldBe(shipped.Outputs);
        }
    }

    [Theory]
    [InlineData("Effects", "flyback.effects")]
    [InlineData("Voice", "flyback.voice")]
    public void Each_says_what_its_inputs_are_for_and_belongs_to_no_pack(string plugin, string id)
    {
        foreach (var shipped in Written(plugin, id).Select(d => Plugins.Get(d.TypeId).ShouldNotBeNull()))
        {
            shipped.Inputs.ShouldAllBe(p => p.Help.Length > 0, shipped.TypeId);
            PackModules.SourceOf(shipped).ShouldBeNull();
        }
    }

    /// <summary>A saved patch holds a module's inputs by their place and turns them by their ranges.</summary>
    [Theory]
    [InlineData("flyback.effects.chorus", "in 0 -1..1", "rate 0.8 0.02..8 from 0.02", "depth 0.5 0..1", "mix 0.5 0..1")]
    [InlineData("flyback.effects.flanger", "in 0 -1..1", "rate 0.3 0.02..5 from 0.02", "depth 0.8 0..1", "feedback 0.5 -0.95..0.95", "mix 0.5 0..1")]
    [InlineData("flyback.effects.phaser", "in 0 -1..1", "rate 0.4 0.02..5 from 0.02", "depth 0.7 0..1", "feedback 0.4 0..0.9", "mix 0.5 0..1")]
    [InlineData("flyback.effects.echo", "in 0 -1..1", "tempo 2 0.25..8", "left 3 0.25..16", "right 2 0.25..16", "feedback 0.45 0..0.95", "mix 0.4 0..1")]
    [InlineData("flyback.voice.osc", "in follows the clock", "freq 1 0..20000 from 0.02", "detune 0.3 0..1", "mix 0.75 0..1", "phase 0 0..1 open", "amp 1 0..2", "bias 0 -2..2")]
    [InlineData("flyback.voice.fold", "in 0 -1..1 Any", "drive 1 0..8", "bias 0 -2..2")]
    [InlineData("flyback.voice.crush", "in 0 -1..1", "bits 8 1..16 Integer", "rate 8000 50..48000 from 50")]
    [InlineData("flyback.voice.decay", "trigger 0 0..1 open", "attack -3 -4..1.5 Duration", "decay -0.7 -4..1.5 Duration", "curve 0.6 0..1")]
    [InlineData("flyback.voice.euclid", "in follows the clock", "rate 4 0..32", "steps 8 1..32 Integer", "hits 3 0..32 Integer", "rotate 0 0..32 Integer", "gate length 0.5 0..1", "curve 3 0.1..16")]
    [InlineData("flyback.voice.stroke", "in follows the clock", "rate 1 0..32", "offset 0 0..1 open", "curve 3 0.1..16")]
    [InlineData("flyback.voice.fade", "in 1 -1..1 Any", "level 0 0..1", "from 0 0..1", "to 1 0..1")]
    [InlineData("flyback.voice.wander", "in follows the clock", "rate 0.1 0..8", "seed 0 0..16", "low 0 -4..4", "high 1 -4..4")]
    [InlineData("flyback.voice.drum", "in follows the clock", "level 1 0..1", "pitch 50 20..400 from 20", "sweep 120 0..1000 from 10", "bend 4 0.5..8", "drive 2 0..16")]
    [InlineData("flyback.voice.bell", "in follows the clock", "freq 440 20..4000 from 20", "level 1 0..1", "ratio 2.76 0.25..16", "index 0.3 0..2")]
    [InlineData("flyback.voice.fm", "in follows the clock", "freq 440 20..4000 from 20", "level 1 0..1", "tone 1 0..2", "ratio2 1 0.25..16", "ratio3 2 0.25..16", "ratio4 3 0.25..16", "index2 0.4 0..2", "index3 0.2 0..2", "index4 0 0..2")]
    [InlineData("flyback.voice.hiss", "in follows the clock", "level 1 0..1", "cutoff 8000 20..12000 from 20", "resonance 0.2 0..1", "gain 1 0..4", "seed 0 0..16 Integer")]
    public void It_has_these_inputs(string typeId, params string[] expected) =>
        Plugins.Get(typeId).ShouldNotBeNull().Inputs.Select(ShippedText.Said).ShouldBe(expected);

    /// <summary>A saved patch holds an output by its place, and Auto maps from its range.</summary>
    [Theory]
    [InlineData("flyback.effects.chorus", "out 0 -4..4", "wide 0 -4..4", "lfo 0 -4..4")]
    [InlineData("flyback.effects.flanger", "out 0 -4..4", "lfo 0 -4..4")]
    [InlineData("flyback.effects.phaser", "out 0 -4..4", "lfo 0 -4..4")]
    [InlineData("flyback.effects.echo", "left 0 -4..4", "right 0 -4..4")]
    [InlineData("flyback.voice.osc", "out 0 -1..1", "wide 0 -1..1")]
    [InlineData("flyback.voice.fold", "out 0 -4..4 Any")]
    [InlineData("flyback.voice.crush", "out 0 -4..4")]
    [InlineData("flyback.voice.decay", "out 0 0..1")]
    [InlineData("flyback.voice.euclid", "gate 0 0..1", "hit 0 0..1", "index 0 0..1", "stroke 0 0..1")]
    [InlineData("flyback.voice.stroke", "out 0 0..1", "phase 0 0..1")]
    [InlineData("flyback.voice.fade", "out 0 -4..4 Any", "gate 0 0..1")]
    [InlineData("flyback.voice.wander", "out 0 -4..4")]
    [InlineData("flyback.voice.drum", "out 0 -4..4")]
    [InlineData("flyback.voice.bell", "out 0 -4..4")]
    [InlineData("flyback.voice.fm", "out 0 -4..4")]
    [InlineData("flyback.voice.hiss", "out 0 -4..4")]
    public void It_has_these_outputs(string typeId, params string[] expected) =>
        Plugins.Get(typeId).ShouldNotBeNull().Outputs.Select(ShippedText.Said).ShouldBe(expected);
}
