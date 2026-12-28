namespace Flyback.Tests;

/// <summary>Music with a beat and no drum in it: soft chords, one on each beat, with nothing below the lowest note's 175 Hz.</summary>
/// <remarks>Linked into each test project that needs it rather than shared through a reference.</remarks>
internal static class ChordLoop
{
    /// <summary>When the first chord is struck, in seconds.</summary>
    public const double First = 0.3;

    private const int Rate = 48_000;

    /// <summary>One chord for four beats, then the next.</summary>
    private static readonly double[][] Chords = [[220, 277, 330], [196, 247, 294], [174.6, 220, 261.6], [196, 247, 311]];

    /// <summary>When every chord of <paramref name="seconds"/> at <paramref name="bpm"/> is struck.</summary>
    public static double[] Struck(double bpm, double seconds) =>
        [.. Enumerable.Range(0, (int)Math.Ceiling((seconds - First) * bpm / 60d)).Select(beat => First + beat * 60d / bpm)];

    /// <summary>The chords as sound at 48 kHz.</summary>
    public static float[] Play(double bpm, double seconds, float volume = 1f)
    {
        var sound = new float[(int)(seconds * Rate)];
        var struck = Struck(bpm, seconds);

        for (var beat = 0; beat < struck.Length; beat++)
        {
            var chord = Chords[beat / 4 % Chords.Length];
            var from = (int)(struck[beat] * Rate);

            for (var i = from; i < Math.Min(sound.Length, from + Rate * 45 / 100); i++)
            {
                var t = (i - from) / (double)Rate;
                var shape = 0.1 * volume * (1d - Math.Exp(-t / 0.005)) * Math.Exp(-t / 0.15);

                foreach (var hertz in chord)
                    sound[i] += (float)(shape * (Math.Sin(Math.Tau * hertz * t) + 0.4 * Math.Sin(2d * Math.Tau * hertz * t)));
            }
        }

        return sound;
    }
}
