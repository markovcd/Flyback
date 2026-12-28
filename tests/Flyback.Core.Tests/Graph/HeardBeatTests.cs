using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Graph;
using Flyback.Tests;
using Shouldly;

namespace Flyback.Core.Tests.Graph;

/// <summary>The beat found in music, most of it with no drum to find it by.</summary>
public class HeardBeatTests
{
    private const int Rate = GlobalConstants.SampleRate;

    /// <summary>How far a beat may fall from the chord it belongs to: under the 45 ms at which two sounds are plainly two.</summary>
    private const double Together = 0.03;

    /// <summary>Plays <paramref name="sound"/> to the beat, and answers when each whole beat after the first fell, <paramref name="from"/> seconds on.</summary>
    private static List<double> Hear(HeardBeat heard, float[] sound, double from = 0d)
    {
        var fell = new List<double>();
        var last = heard.Running ? Math.Floor(heard.Beat) : double.NaN;

        for (var frame = 0; frame < sound.Length; frame++)
        {
            heard.Hear(sound[frame], sound[frame]);
            if (!heard.Running) continue;

            if (double.IsNaN(last)) last = Math.Floor(heard.Beat);
            if (Math.Floor(heard.Beat) <= last) continue;

            last = Math.Floor(heard.Beat);
            fell.Add(from + frame / (double)Rate);
        }

        return fell;
    }

    private static double Furthest(IEnumerable<double> fell, double[] struck) =>
        fell.Max(at => struck.Min(chord => Math.Abs(chord - at)));

    [Theory]
    [InlineData(76)]
    [InlineData(100)]
    [InlineData(128)]
    [InlineData(150)]
    [InlineData(174)]
    public void Chords_with_no_drum_give_their_tempo_and_their_beats(double bpm)
    {
        var heard = new HeardBeat(Rate);

        var fell = Hear(heard, ChordLoop.Play(bpm, 16)).Where(at => at > 8).ToList();

        heard.Running.ShouldBeTrue();
        ((double)heard.Bpm).ShouldBe(bpm, bpm * 0.01);
        ((double)fell.Count).ShouldBe(8 * bpm / 60, 1.5);
        Furthest(fell, ChordLoop.Struck(bpm, 17)).ShouldBeLessThan(Together);
    }

    [Fact]
    public void Drums_give_theirs_too()
    {
        var heard = new HeardBeat(Rate);

        Hear(heard, DrumLoop.Drums(12));

        ((double)heard.Bpm).ShouldBe(120, 1.2);
    }

    [Fact]
    public void Music_a_hundredth_as_loud_is_heard_as_well()
    {
        var heard = new HeardBeat(Rate);

        Hear(heard, ChordLoop.Play(100, 12, volume: 0.01f));

        heard.Running.ShouldBeTrue();
        ((double)heard.Bpm).ShouldBe(100, 1);
    }

    [Fact]
    public void Another_rate_hears_the_same_tempo()
    {
        var heard = new HeardBeat(Rate / 2);

        Hear(heard, [.. ChordLoop.Play(100, 12).Where((_, i) => i % 2 == 0)]);

        ((double)heard.Bpm).ShouldBe(100, 1);
    }

    [Fact]
    public void Noise_a_held_tone_and_silence_have_no_beat()
    {
        var random = new Random(7);

        foreach (var sound in (float[][])
                 [
                     [.. Enumerable.Range(0, Rate * 20).Select(_ => (float)(random.NextDouble() - 0.5))],
                     DrumLoop.Tone(220, 0.5f, 20),
                     new float[Rate * 20],
                 ])
        {
            var heard = new HeardBeat(Rate);
            Hear(heard, sound);

            heard.Running.ShouldBeFalse();
            heard.Rate.ShouldBe(0f);
            heard.Beat.ShouldBe(0f);
        }
    }

    [Fact]
    public void The_beat_goes_on_through_a_break_and_is_still_with_the_music_after()
    {
        var heard = new HeardBeat(Rate);
        var struck = ChordLoop.Struck(100, 30);

        Hear(heard, ChordLoop.Play(100, 12));
        var alone = Hear(heard, new float[Rate * 6], from: 12);

        ((double)alone.Count).ShouldBe(10, 1);
        Furthest(alone, struck).ShouldBeLessThan(0.06);

        heard.Starts.ShouldBe(1f);
    }

    [Fact]
    public void Music_at_a_new_tempo_is_taken_up_without_starting_again()
    {
        var heard = new HeardBeat(Rate);

        Hear(heard, ChordLoop.Play(100, 12));
        var before = heard.Beat;
        Hear(heard, ChordLoop.Play(140, 12));

        ((double)heard.Bpm).ShouldBe(140, 1.4);
        heard.Beat.ShouldBeGreaterThan(before);
        heard.Starts.ShouldBe(1f);
    }

    [Fact]
    public void A_beat_forgotten_is_heard_afresh()
    {
        var heard = new HeardBeat(Rate);

        Hear(heard, ChordLoop.Play(100, 10));
        heard.Forget();
        Hear(heard, new float[Rate]);

        heard.Running.ShouldBeFalse();
        heard.Beat.ShouldBe(0f);

        Hear(heard, ChordLoop.Play(100, 10));

        heard.Running.ShouldBeTrue();
        heard.Starts.ShouldBe(2f);
    }

    [Fact]
    public void Sound_waiting_to_be_heard_puts_the_beat_ahead_by_as_long()
    {
        var heard = new HeardBeat(Rate);
        Hear(heard, ChordLoop.Play(120, 10));

        var now = heard.Beat;
        heard.Behind(0.1);

        ((double)(heard.Beat - now)).ShouldBe(0.1 * heard.Rate, 0.01);
    }

    [Fact]
    public void A_block_is_written_only_when_the_beat_has_moved_most_of_a_tick()
    {
        var heard = new HeardBeat(Rate);
        var block = new LiveValues([MidiSignal.ClockKey(MidiSources.LineIn, MidiSignal.Beat), MidiSignal.ClockKey(MidiSources.LineIn, MidiSignal.Bpm)]);
        Hear(heard, ChordLoop.Play(120, 10));

        heard.WriteTo(block);
        var first = block.Storage[0];
        first.ShouldBe(heard.Beat);
        block.Storage[1].ShouldBe(heard.Bpm);

        // A hundredth of a second is a fiftieth of a beat here, less than three quarters of a tick.
        Hear(heard, new float[Rate / 100]);
        heard.WriteTo(block);
        block.Storage[0].ShouldBe(first);

        Hear(heard, new float[Rate / 50]);
        heard.WriteTo(block);
        block.Storage[0].ShouldBe(heard.Beat);
    }

    /// <summary>It is heard on the audio thread, where an allocation is a click waiting to happen.</summary>
    [Fact]
    public void Hearing_allocates_nothing()
    {
        var heard = new HeardBeat(Rate);
        var block = new LiveValues([MidiSignal.ClockKey(MidiSources.LineIn, MidiSignal.Beat)]);
        var sound = ChordLoop.Play(120, 6);

        void Play()
        {
            foreach (var sample in sound)
                if (heard.Hear(sample, sample))
                    heard.WriteTo(block);
        }

        Play();

        var before = GC.GetAllocatedBytesForCurrentThread();
        Play();
        (GC.GetAllocatedBytesForCurrentThread() - before).ShouldBe(0);
    }
}
