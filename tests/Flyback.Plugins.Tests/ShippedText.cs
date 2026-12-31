using Flyback.Core;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Language;
using Flyback.Engine.Packs;
using Flyback.Tests;
using Shouldly;

namespace Flyback.Plugins.Tests;

/// <summary>The modules a shipped plugin writes in the text: read as a pack, said, drawn and heard.</summary>
internal static class ShippedText
{
    private const int Rate = GlobalConstants.SampleRate;

    private static readonly ModuleCatalog Modules = ShippedPlugins.Loaded.Modules;

    /// <summary>Moments through half a second, in samples.</summary>
    private static readonly int[] Moments = [1000, 5000, 9000, 14000, 20000, 23999];

    /// <summary>Places along the middle row, of the 64 <see cref="Drawn"/> reads.</summary>
    private static readonly int[] Places = [3, 14, 25, 38, 47, 61];

    /// <summary>The engine's modules and those <paramref name="plugin"/> writes in <paramref name="file"/>, read as an installed pack's are.</summary>
    public static ModuleCatalog Pack(string plugin, string file)
    {
        var (catalog, issues) = PackModules.Into(NodeCatalog.BuiltIn, File.ReadAllText(Repository.Path("src", "plugins", $"Flyback.Plugins.{plugin}", "Modules", file)));

        issues.ShouldBeEmpty(string.Join("; ", issues.Select(i => $"line {i.Line}: {i.Message}")));

        return catalog;
    }

    /// <summary>
    /// What a saved patch, a knob and a wire depend on: a socket's name, where it rests, its range,
    /// where its decades start, and whatever else is not a plain number read as it comes.
    /// </summary>
    public static string Said(PortSpec port)
    {
        if (port.NormalledTo is { } source)
            return $"{port.Name} follows {(source == NodeCatalog.Clock ? "the clock" : source == NodeCatalog.Across ? "x" : "y")}";

        var said = FormattableString.Invariant($"{port.Name} {port.Default} {port.Min}..{port.Max}");

        if (port.Knee > 0f) said += FormattableString.Invariant($" from {port.Knee}");
        if (port.Display != PortDisplay.Number) said += $" {port.Display}";
        if (port.Kind != PortKind.Scalar) said += $" {port.Kind}";
        if (port.Lenient) said += " open";

        return said;
    }

    /// <summary>Holds <paramref name="heard"/> to a value at each of <see cref="Moments"/>.</summary>
    /// <remarks>
    /// Sine, tangent and power differ in their last bits from one system's maths library to
    /// another's, and a feedback loop carries that along: a hundred decibels under the sound.
    /// </remarks>
    public static void ShouldSound(float[] heard, float[] expected)
    {
        for (var i = 0; i < Moments.Length; i++) heard[Moments[i]].ShouldBe(expected[i], 1e-5f, $"sample {Moments[i]}");
    }

    /// <summary>What <paramref name="text"/> draws along the middle row, at 64 places from left to right.</summary>
    public static float[] Drawn(string text)
    {
        var program = Built(text).CompileForVideo(Modules).Program;
        var registers = program.AllocateRegisters();

        return [.. Enumerable.Range(0, 64).Select(i =>
        {
            program.Evaluate(i / 32f - 1f, 0f, i * 0.37, registers, default);
            return (float)registers[program.OutputBase];
        })];
    }

    /// <summary>Holds what <paramref name="text"/> draws to a value at each of <see cref="Places"/>.</summary>
    public static void ShouldDraw(string text, float[] expected)
    {
        var drawn = Drawn(text);

        for (var i = 0; i < Places.Length; i++) drawn[Places[i]].ShouldBe(expected[i], 1e-5f, $"place {Places[i]}");
    }

    private static Patch Built(string text)
    {
        var load = PatchLanguage.Build(text + "\nout.volume = 1\n", Modules);

        load.Issues.Where(i => i.IsError).ShouldBeEmpty(load.Report);

        return load.Patch;
    }

    /// <summary>Half a second of what <paramref name="text"/> sends to the left, Coordinates' x a steady noise.</summary>
    public static float[] Heard(string text)
    {
        var program = Built(text).CompileForAudio(Modules).Program;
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
