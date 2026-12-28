using Flyback.Core.Graph;
using Flyback.Engine.Compile;
using Flyback.Engine.Render;

namespace Flyback.Engine.Graph;

/// <summary>
/// The beat heard in the sound input, kick or none, kept as a steady clock and written
/// as the five numbers a Clock In follows (ADR-0246).
/// </summary>
/// <remarks>
/// <see cref="BeatOdds"/> says where the beat likely is a hundred times a second; this
/// starts counting once that has been certain for a second, and from then on only leans
/// toward it, so the beat stays even and carries on through a break. A guess that stays
/// elsewhere for two beats is taken up at once: the music has moved, or it was wrong.
/// <para>
/// Heard on the thread that renders the sound, and read there and on the picture's.
/// Nothing here allocates once built.
/// </para>
/// </remarks>
internal sealed class HeardBeat(int sampleRate)
{
    /// <summary>How certain the guess has to be to count, a level noise never reaches.</summary>
    private const double Certain = 0.4;

    /// <summary>How many hops in a row it has to be certain before the first beat.</summary>
    private const int Holding = OnsetStrength.HopsPerSecond;

    /// <summary>The share of a beat, and of the tempo, within which a guess is the same beat played a little early or late.</summary>
    private const double SamePlace = 0.25, SameTempo = 0.08;

    /// <summary>The share of the distance to the guess made up each hop, in beats and in tempo.</summary>
    private const double Pull = 0.04, Follow = 0.003;

    /// <summary>How many beats a guess has to stay elsewhere before it is taken up.</summary>
    private const double Patience = 2d;

    /// <summary>How much of the newest reading of the input's lag is taken on, so that frames arriving in lumps do not shake the beat.</summary>
    private const double Settling = 0.02;

    /// <summary>
    /// How far the beat moves before it is worth writing again: three quarters of a MIDI
    /// clock's tick. More than the half tick a Clock In takes for one, so no writing is missed.
    /// </summary>
    private const float Step = 0.75f / MidiSignal.TicksPerBeat;

    private static readonly string BeatKey = MidiSignal.ClockKey(MidiSources.LineIn, MidiSignal.Beat);
    private static readonly string RateKey = MidiSignal.ClockKey(MidiSources.LineIn, MidiSignal.Rate);
    private static readonly string BpmKey = MidiSignal.ClockKey(MidiSources.LineIn, MidiSignal.Bpm);
    private static readonly string RunningKey = MidiSignal.ClockKey(MidiSources.LineIn, MidiSignal.Running);
    private static readonly string StartsKey = MidiSignal.ClockKey(MidiSources.LineIn, MidiSignal.Starts);

    private readonly OnsetStrength onsets = new(sampleRate);
    private readonly BeatOdds odds = new();

    /// <summary>The beat as of the last whole hop, how far it moves each hop, and how many samples have gone by since.</summary>
    private double beat;
    private double rate;
    private int since;

    private double lag = double.NaN;
    private int certain;
    private double astray;
    private volatile bool forget;

    /// <summary>Beats since it was first heard, as of now, at the place the sound came from.</summary>
    public float Beat => (float)(Running ? beat + rate * since * OnsetStrength.HopsPerSecond / sampleRate + Rate * Lag : beat);

    /// <summary>Beats a second, and nought until a beat is heard.</summary>
    public float Rate => Running ? (float)(rate * OnsetStrength.HopsPerSecond) : 0f;

    public float Bpm => (float)(rate * OnsetStrength.HopsPerSecond * 60d);

    /// <summary>Whether a beat has been heard. It stays so through a break, until <see cref="Forget"/>.</summary>
    public bool Running { get; private set; }

    /// <summary>How many times a beat has been heard afresh.</summary>
    public float Starts { get; private set; }

    /// <summary>How certain the last guess was, from 0 to 1, whether or not the beat follows it.</summary>
    public double Certainty => odds.Certainty;

    /// <summary>How long ago what is heard now reached the machine, in seconds, as <see cref="Behind"/> has told it.</summary>
    private double Lag => double.IsNaN(lag) ? 0d : lag;

    /// <summary>The beat for a program that reads it, or null where none does or there is nothing to hear.</summary>
    public static HeardBeat? For(ILineInSource? input, int sampleRate, params CompiledPatch?[] programs) =>
        input is not null && programs.Any(program => program is not null && ReadBy(program.LiveInputs)) ? new HeardBeat(sampleRate) : null;

    /// <summary>Whether a program with these live inputs follows the heard beat.</summary>
    public static bool ReadBy(IReadOnlyList<string> keys)
    {
        for (var i = 0; i < keys.Count; i++)
            if (Is(keys[i]))
                return true;

        return false;
    }

    /// <summary>Whether a live input is one of the heard beat's.</summary>
    public static bool Is(string key) => key == BeatKey || key == RateKey || key == BpmKey || key == RunningKey || key == StartsKey;

    /// <summary>Drops the beat, for a sound input just opened: it is heard afresh. Safe from any thread.</summary>
    public void Forget() => forget = true;

    /// <summary>Says how many seconds of sound are waiting to be heard, which the beat is given ahead by.</summary>
    public void Behind(double seconds) => lag = double.IsNaN(lag) ? seconds : lag + (seconds - lag) * Settling;

    /// <summary>Takes one frame. True where it was worth looking at the beat again.</summary>
    public bool Hear(float left, float right)
    {
        if (forget) Drop();

        since++;
        if (!onsets.Hear((left + right) * 0.5)) return false;

        since = 0;
        odds.Hear(onsets.Strength);
        Keep();
        return true;
    }

    /// <summary>Puts the beat into a program's live-input block, where it has moved since it was last put there.</summary>
    public void WriteTo(LiveValues block)
    {
        var now = Beat;
        var running = Running ? 1f : 0f;

        if (block.Find(BeatKey) is { } written && Math.Abs(now - written) < Step
            && (block.Find(RunningKey) ?? running).Equals(running)
            && (block.Find(StartsKey) ?? Starts).Equals(Starts))
        {
            return;
        }

        block.Set(BeatKey, now);
        block.Set(RateKey, Rate);
        block.Set(BpmKey, Bpm);
        block.Set(RunningKey, running);
        block.Set(StartsKey, Starts);
    }

    private void Drop()
    {
        forget = false;
        odds.Reset();
        Running = false;
        beat = 0d;
        certain = 0;
        astray = 0d;
        lag = double.NaN;
    }

    /// <summary>Moves the beat on by a hop, leaning toward the latest guess.</summary>
    private void Keep()
    {
        var guessed = 1d / odds.Length;
        var sure = odds.Certainty;

        if (!Running)
        {
            certain = sure > Certain ? certain + 1 : 0;
            if (certain < Holding) return;

            beat = odds.Phase;
            rate = guessed;
            astray = 0d;
            Running = true;
            Starts++;
            return;
        }

        beat += rate;

        var off = odds.Phase - beat;
        off -= Math.Floor(off + 0.5);

        if (Math.Abs(off) < SamePlace && Math.Abs(guessed / rate - 1d) < SameTempo)
        {
            astray = Math.Max(0d, astray - 2d);
            beat += Pull * sure * off;
            rate += Follow * sure * (guessed - rate);
            return;
        }

        if (sure <= Certain || ++astray <= Patience * odds.Length) return;

        beat += off;
        rate = guessed;
        astray = 0d;
    }
}
