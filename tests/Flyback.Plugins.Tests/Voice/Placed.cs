using System.Text.Json.Nodes;
using Flyback.Core.Graph;
using Flyback.Engine.Compile;

namespace Flyback.Plugins.Tests.Voice;

/// <summary>One module on its own between Coordinates and the Output, and the patch read a moment at a time.</summary>
internal static class Placed
{
    private static readonly ModuleCatalog Catalog = ShippedPlugins.Loaded.Modules;

    /// <summary>
    /// The module with x on its input <paramref name="input"/>, the one a test can vary per
    /// sample, and its output <paramref name="output"/> on the Output's <paramref name="into"/>.
    /// </summary>
    /// <param name="settings">What it is set to, filed under the module's own name.</param>
    public static Patch Fed(string typeId, int input, (int Port, float Value)[] knobs, int output = 0, int into = OutputModule.LeftPort, params (string Key, string Value)[] settings)
    {
        var b = new PatchBuilder(Catalog);
        var coord = b.Add("coord");
        var module = b.Add(typeId, knobs);
        var sink = b.Add(OutputModule.TypeId, (OutputModule.VolumePort, 1f));

        if (settings.Length > 0)
            module.SetState(typeId.Split('.')[^1], new JsonObject(settings.Select(s => KeyValuePair.Create(s.Key, (JsonNode?)s.Value))));

        b.Wire(coord, 0, module, input).Wire(module, output, sink, into);

        return b.Patch;
    }

    /// <summary>The module with nothing wired into it, so it runs on the clock.</summary>
    public static Patch Alone(string typeId, int output, bool video, params (int Port, float Value)[] knobs)
    {
        var b = new PatchBuilder(Catalog);
        var module = b.Add(typeId, knobs);
        var sink = b.Add(OutputModule.TypeId, (OutputModule.VolumePort, 1f));

        b.Wire(module, output, sink, video ? OutputModule.ColorPort : OutputModule.LeftPort);

        return b.Patch;
    }

    /// <summary>What reaches the speakers' left, or the screen at (x, y), at each moment asked for, with no memory behind it.</summary>
    public static Func<double, double> Read(Patch patch, bool video = false, float x = 0f, float y = 0f)
    {
        var program = video ? patch.CompileForVideo(Catalog).Program : patch.CompileForAudio(Catalog).Program;
        var registers = program.AllocateRegisters();

        return t =>
        {
            program.Evaluate(x, y, t, registers, default);
            return registers[program.OutputBase];
        };
    }
}
