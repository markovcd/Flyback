using Flyback.Core;
using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Flyback.Engine.Compile;
using Flyback.Engine.Language;
using Flyback.Engine.Packs;
using Flyback.Tests;
using Shouldly;
using Xunit;

namespace Flyback.Plugins.Tests.Effects;

/// <summary>
/// The Effects plugin's modules, written in the text, held to the same text read as an
/// installed pack: every setting builds, with the same sockets, sound and picture.
/// </summary>
public class EffectsPackTests
{
    private const int Rate = GlobalConstants.SampleRate;

    private static readonly ModuleCatalog Plugin = ShippedPlugins.Loaded.Modules;

    private static readonly ModuleCatalog Pack = Packed();

    private static ModuleCatalog Packed()
    {
        var (catalog, issues) = PackModules.Into(NodeCatalog.BuiltIn, File.ReadAllText(Repository.Path("src", "plugins", "Flyback.Plugins.Effects", "Modules", "flyback.effects.fbks")));

        issues.ShouldBeEmpty(string.Join("; ", issues.Select(i => $"line {i.Line}: {i.Message}")));

        return catalog;
    }

    [Theory]
    [InlineData("flyback.effects.chorus")]
    [InlineData("flyback.effects.flanger")]
    [InlineData("flyback.effects.phaser")]
    [InlineData("flyback.effects.echo")]
    public void Read_as_a_pack_it_offers_the_plugins_module_by_the_same_id_with_the_same_sockets(string typeId)
    {
        var pack = Pack.Get(typeId).ShouldNotBeNull();
        var plugin = Plugin.Get(typeId).ShouldNotBeNull();

        pack.Name.ShouldBe(plugin.Name);
        pack.Category.ShouldBe(plugin.Category);
        pack.Inputs.Select(p => (p.Name, p.Default)).ShouldBe(plugin.Inputs.Select(p => (p.Name, p.Default)));
        pack.Outputs.Select(p => (p.Name, p.Help)).ShouldBe(plugin.Outputs.Select(p => (p.Name, p.Help)));
    }

    /// <summary>A saved patch holds a module's inputs by their place and turns them by their ranges.</summary>
    [Theory]
    [InlineData("flyback.effects.chorus", "in 0 -1..1", "rate 0.8 0.02..8 from 0.02", "depth 0.5 0..1", "mix 0.5 0..1")]
    [InlineData("flyback.effects.flanger", "in 0 -1..1", "rate 0.3 0.02..5 from 0.02", "depth 0.8 0..1", "feedback 0.5 -0.95..0.95", "mix 0.5 0..1")]
    [InlineData("flyback.effects.phaser", "in 0 -1..1", "rate 0.4 0.02..5 from 0.02", "depth 0.7 0..1", "feedback 0.4 0..0.9", "mix 0.5 0..1")]
    [InlineData("flyback.effects.echo", "in 0 -1..1", "tempo 2 0.25..8", "left 3 0.25..16", "right 2 0.25..16", "feedback 0.45 0..0.95", "mix 0.4 0..1")]
    public void The_plugins_module_has_these_inputs(string typeId, params string[] expected)
    {
        var inputs = Plugin.Get(typeId).ShouldNotBeNull().Inputs;

        inputs.ShouldAllBe(p => p.Kind == PortKind.Scalar);
        inputs.Select(p => FormattableString.Invariant($"{p.Name} {p.Default} {p.Min}..{p.Max}") + (p.Knee > 0f ? FormattableString.Invariant($" from {p.Knee}") : ""))
            .ShouldBe(expected);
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

    [Theory]
    [InlineData("flyback.effects.chorus")]
    [InlineData("flyback.effects.flanger")]
    [InlineData("flyback.effects.phaser")]
    [InlineData("flyback.effects.echo")]
    public void The_plugins_module_says_what_each_input_is_for_and_belongs_to_no_pack(string typeId)
    {
        var plugin = Plugin.Get(typeId).ShouldNotBeNull();

        plugin.Inputs.ShouldAllBe(p => p.Help.Length > 0);
        plugin.Skin.ShouldBeOfType<ModuleSkin.Palette>().Glyph.ShouldNotBeNullOrEmpty();
        PackModules.SourceOf(plugin).ShouldBeNull();
    }

    /// <summary>Moments through half a second of noise, in samples.</summary>
    private static readonly int[] Moments = [1000, 5000, 9000, 14000, 20000, 23999];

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
        var heard = Heard(text, Plugin);

        // Sine, tangent and power differ in their last bits from one system's maths library to
        // another's, and a feedback loop carries that along: a hundred decibels under the sound.
        for (var i = 0; i < Moments.Length; i++) heard[Moments[i]].ShouldBe(expected[i], 1e-5f, $"sample {Moments[i]}");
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
        var drawn = Drawn($"{text} |> out.color", Plugin);

        for (var i = 0; i < drawn.Length; i++) drawn[i].ShouldBe(i / 32f - 1f, 1e-6f);
    }

    private static float[] Drawn(string text, ModuleCatalog catalog)
    {
        var program = Built(text, catalog).CompileForVideo(catalog).Program;
        var registers = program.AllocateRegisters();

        return [.. Enumerable.Range(0, 64).Select(i =>
        {
            program.Evaluate(i / 32f - 1f, 0f, i * 0.37, registers, default);
            return (float)registers[program.OutputBase];
        })];
    }

    private static Patch Built(string text, ModuleCatalog catalog)
    {
        var load = PatchLanguage.Build(text + "\nout.volume = 1\n", catalog);

        load.Issues.Where(i => i.IsError).ShouldBeEmpty(load.Report);

        return load.Patch;
    }

    private static float[] Heard(string text, ModuleCatalog catalog)
    {
        var program = Built(text, catalog).CompileForAudio(catalog).Program;
        var state = new DelayState(program, Rate);
        var registers = program.AllocateRegisters();
        var random = new Random(7);
        var output = new float[Rate / 2];

        for (var i = 0; i < output.Length; i++)
        {
            program.Evaluate(random.NextSingle() * 2 - 1, 0f, i / (double)Rate, registers, default, state);
            output[i] = (float)registers[program.OutputBase];
        }

        return output;
    }
}
