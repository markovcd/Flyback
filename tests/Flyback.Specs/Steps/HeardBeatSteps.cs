using System.Text.Json.Nodes;
using Flyback.Core;
using Flyback.Core.Graph;
using Flyback.Core.Graph.Extras;
using Flyback.Engine.Render;
using Flyback.Specs.Support;
using Flyback.Tests;
using Reqnroll;
using Shouldly;

namespace Flyback.Specs.Steps;

/// <summary>A Clock In following the beat in what the Line In hears, and when its beats fall.</summary>
[Binding]
public sealed class HeardBeatSteps(PatchContext context)
{
    private double bpm;
    private double length;
    private List<double> fell = [];

    /// <summary>The share of the beat gone by, which drops from 1 to 0 on each beat, is what the speakers carry.</summary>
    [Given("a Clock In follows the beat the Line In hears")]
    public void GivenAClockIn()
    {
        context.Add("clock", MidiModules.ClockTypeId)
            .SetState(MidiClockExtra.StateKey, new JsonObject { [MidiClockExtra.DeviceField] = MidiSources.LineIn });
        context.Add("share", "math.fract");
        context.Add("screen", OutputModule.TypeId);
        context.Wire("clock", "beats", "share", "in");
        context.Wire("share", "out", "screen", "left");
        context.SetInput("screen", "volume", 1f);
    }

    [When("it hears {int} seconds of chords at {int} BPM, with no kick")]
    public void WhenItHearsChords(int seconds, int tempo) => WhenItHearsChordsThenSilence(seconds, tempo, 0);

    [When("it hears {int} seconds of chords at {int} BPM, with no kick, then {int} of silence")]
    public void WhenItHearsChordsThenSilence(int seconds, int tempo, int silent)
    {
        bpm = tempo;
        Hear([.. ChordLoop.Play(tempo, seconds), .. new float[silent * GlobalConstants.SampleRate]]);
    }

    [When("it hears a {int} Hz tone held for {int} seconds")]
    public void WhenItHearsATone(int hertz, int seconds) => Hear(DrumLoop.Tone(hertz, 0.5f, seconds));

    [Then("from {int} seconds on its beats fall on the chords")]
    public void ThenOnTheChords(int from) => OnTheChords(fell, bpm, from, length);

    /// <summary>Within a tenth of a beat: with nothing to hear, a tempo heard half a percent off runs 25 ms away in five seconds.</summary>
    [Then("from {int} seconds on its beats fall where the chords do or would have, to a tenth of a beat")]
    public void ThenWhereTheChordsWouldBe(int from) => OnTheChords(fell, bpm, from, length, 0.1 * 60 / bpm);

    [Then("it has no beats")]
    public void ThenNoBeats() => fell.ShouldBeEmpty();

    private void Hear(float[] sound)
    {
        length = sound.Length / (double)GlobalConstants.SampleRate;
        fell = Falls(context.RenderAudio(sound.Length, new RecordedLineIn(sound)));
    }

    /// <summary>Checks that every chord from <paramref name="from"/> to <paramref name="until"/> seconds has its beat, and that no beat is elsewhere.</summary>
    internal static void OnTheChords(List<double> fell, double bpm, double from, double until, double within = 0.04)
    {
        var struck = ChordLoop.Struck(bpm, until + 1);
        var late = fell.Where(at => at >= from).ToList();

        late.ShouldAllBe(at => struck.Any(chord => Math.Abs(chord - at) < within));
        ((double)late.Count).ShouldBe((until - from) * bpm / 60, 1.5);
    }

    /// <summary>When a share of the beat gone by drops, in seconds, in the left of <paramref name="stereo"/>.</summary>
    internal static List<double> Falls(float[] stereo)
    {
        const int Millisecond = GlobalConstants.SampleRate / 1000;
        var falls = new List<double>();

        for (var frame = Millisecond; frame < stereo.Length / 2; frame++)
        {
            var at = frame / (double)GlobalConstants.SampleRate;

            if (stereo[(frame - Millisecond) * 2] - stereo[frame * 2] > 0.5f && (falls.Count == 0 || at - falls[^1] > 0.1))
                falls.Add(at);
        }

        return falls;
    }
}
