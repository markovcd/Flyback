using System.Text.Json.Nodes;
using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Flyback.Engine.Compile;
using Flyback.Engine.Graph;
using Flyback.Engine.Render;
using Flyback.Tests;
using Shouldly;

namespace Flyback.Core.Tests.Rendering;

/// <summary>A Clock In following the beat the Line In hears, in the sound and in the picture.</summary>
public class HeardBeatRenderTests
{
    private const int Rate = GlobalConstants.SampleRate;
    private const int BeatsPort = 0, BpmPort = 1;

    /// <summary>A Clock In on the heard beat, its output worked by <paramref name="by"/> and <paramref name="amount"/> on <paramref name="sink"/>.</summary>
    private static Patch Following(int port, string by, float amount, int sink)
    {
        var builder = new PatchBuilder(NodeCatalog.BuiltIn);
        var clock = builder.Add(MidiModules.ClockTypeId, 0, 0);
        clock.SetState(MidiClockExtra.StateKey, new JsonObject { [MidiClockExtra.DeviceField] = MidiSources.LineIn });
        var worked = builder.Add(by, 0, 0, (1, amount));
        var output = builder.Add(OutputModule.TypeId, 0, 0, (OutputModule.VolumePort, 1f));

        return builder.Wire(clock, port, worked, 0).Wire(worked, 0, output, sink).Patch;
    }

    private static float[] Render(CompiledPatch sound, float[] music, int buffer)
    {
        var input = new RecordedLineIn(music);
        var speakers = new AudioRenderer(oversample: 1) { Input = input, Beat = HeardBeat.For(input, Rate, sound) };
        var live = new LiveValues(sound.LiveInputs);
        var memory = speakers.DelayMemoryFor(sound);
        var heard = new float[music.Length * 2];

        for (var at = 0; at < heard.Length; at += buffer * 2)
            speakers.Render(sound, heard.AsSpan(at, Math.Min(buffer * 2, heard.Length - at)), memory, live);

        return heard;
    }

    /// <summary>When the share of the beat gone by drops from 1 to 0, in seconds.</summary>
    private static List<double> Falls(float[] stereo)
    {
        var falls = new List<double>();

        for (var frame = 48; frame < stereo.Length / 2; frame++)
            if (stereo[(frame - 48) * 2] - stereo[frame * 2] > 0.5f && (falls.Count == 0 || frame / (double)Rate - falls[^1] > 0.1))
                falls.Add(frame / (double)Rate);

        return falls;
    }

    [Theory]
    [InlineData(480)]
    [InlineData(1024)]
    [InlineData(8192)]
    public void The_sound_keeps_time_with_the_chords_however_long_its_buffers_are(int buffer)
    {
        var sound = Following(BeatsPort, "math.mod", 1f, OutputModule.LeftPort).CompileForAudio(NodeCatalog.BuiltIn).Program;

        var falls = Falls(Render(sound, ChordLoop.Play(120, 12), buffer)).Where(at => at > 5).ToList();

        falls.Count.ShouldBe(14);
        falls.ShouldAllBe(at => ChordLoop.Struck(120, 13).Any(chord => Math.Abs(chord - at) < 0.03));
    }

    [Fact]
    public void A_picture_that_follows_the_beat_has_it_when_the_sound_does_not()
    {
        var picture = Following(BpmPort, "math.mul", 1f / 200, OutputModule.ColorPort).CompileForVideo(NodeCatalog.BuiltIn).Program;
        var sound = Presets.Drone(NodeCatalog.BuiltIn).CompileForAudio(NodeCatalog.BuiltIn).Program;

        Shade(picture, sound, ChordLoop.Play(100, 10)).ShouldBe(0.5, 0.01);
        Shade(picture, sound, new float[Rate * 10]).ShouldBe(0, 0.01);
    }

    [Fact]
    public void Nothing_listens_for_a_beat_nothing_follows()
    {
        var follows = Following(BpmPort, "math.mul", 1f / 200, OutputModule.LeftPort).CompileForAudio(NodeCatalog.BuiltIn).Program;
        var deaf = Presets.Drone(NodeCatalog.BuiltIn).CompileForAudio(NodeCatalog.BuiltIn).Program;

        HeardBeat.For(new RecordedLineIn([]), Rate, follows).ShouldNotBeNull();
        HeardBeat.For(new RecordedLineIn([]), Rate, deaf, null).ShouldBeNull();
        HeardBeat.For(null, Rate, follows).ShouldBeNull();
    }

    /// <summary>How bright the picture is ten seconds in, from 0 to 1, with <paramref name="music"/> on the Line In.</summary>
    private static double Shade(CompiledPatch picture, CompiledPatch sound, float[] music)
    {
        var input = new RecordedLineIn(music);
        var speakers = new AudioRenderer(oversample: 1) { Input = input, Beat = HeardBeat.For(input, Rate, sound, picture) };
        var pixels = new byte[4 * 4 * 4];

        StillFrame.Draw(new SynthRenderer(), picture, 10, 25, 4, 4, pixels, 16, speakers, sound);

        return pixels[0] / 255d;
    }
}
