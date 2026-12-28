namespace Flyback.Engine.Graph;

/// <summary>
/// How suddenly a sound is starting, a hundred times a second: near nought while it
/// holds or fades, toward one as a drum, a chord or a plucked note begins.
/// </summary>
/// <remarks>
/// The sound goes through a dozen bands, and what counts is how far each band's level
/// rises on a logarithmic scale, so a new note in one band shows under a louder one
/// held in another. Every level is read against the loudest lately and every rise
/// against the usual one, so the volume does not matter.
/// </remarks>
internal sealed class OnsetStrength
{
    /// <summary>How many times a second the strength is worked out.</summary>
    public const int HopsPerSecond = 100;

    private const int Bands = 12;

    /// <summary>The lowest and highest edge of the bands, in hertz.</summary>
    private const double Lowest = 50d, Highest = 10_000d;

    /// <summary>How far a level has to rise above the quietest that counts, against the loudest lately, before it is heard as louder.</summary>
    private const double Compression = 3d;

    /// <summary>What the loudest level lately keeps of itself each hop: about four seconds of memory.</summary>
    private const double LoudestKeeps = 0.9977;

    /// <summary>The level under which nothing is playing, far below any microphone's own noise.</summary>
    private const double Silence = 1e-10;

    /// <summary>How many times the usual rise is worth a half.</summary>
    private const double UsualRises = 16d;

    /// <summary>How much of the newest rise the usual one takes on each hop: about four seconds of memory.</summary>
    private const double Newest = 0.0025;

    private readonly double hop;
    private readonly double[] gain = new double[Bands];
    private readonly double[] a1 = new double[Bands];
    private readonly double[] a2 = new double[Bands];
    private readonly double[] first = new double[Bands];
    private readonly double[] second = new double[Bands];
    private readonly double[] power = new double[Bands];
    private readonly double[] level = new double[Bands];

    private int heard;
    private double due;
    private double loudest;
    private double usual;
    private long hops;

    public OnsetStrength(int sampleRate)
    {
        hop = sampleRate / (double)HopsPerSecond;
        due = hop;

        var highest = Math.Min(Highest, sampleRate * 0.45);
        var step = Math.Pow(highest / Lowest, 1d / Bands);

        for (var band = 0; band < Bands; band++)
        {
            var low = Lowest * Math.Pow(step, band);
            var center = low * Math.Sqrt(step);
            var turn = Math.Tau * center / sampleRate;
            var width = Math.Sin(turn) * (low * step - low) / (2d * center);

            gain[band] = width / (1d + width);
            a1[band] = -2d * Math.Cos(turn) / (1d + width);
            a2[band] = (1d - width) / (1d + width);
        }
    }

    /// <summary>The strength over the last whole hop, from 0 to 1.</summary>
    public double Strength { get; private set; }

    /// <summary>Takes one sample. True where it ended a hop, and <see cref="Strength"/> is new.</summary>
    public bool Hear(double sample)
    {
        for (var band = 0; band < Bands; band++)
        {
            var driven = gain[band] * sample;
            var passed = driven + first[band];

            first[band] = second[band] - a1[band] * passed;
            second[band] = -driven - a2[band] * passed;
            power[band] += passed * passed;
        }

        if (++heard < due) return false;

        Rise();

        due += hop - heard;
        heard = 0;
        return true;
    }

    private void Rise()
    {
        var mean = 0d;
        for (var band = 0; band < Bands; band++) mean += power[band] / (heard * Bands);

        loudest = Math.Max(mean, loudest * LoudestKeeps);

        var rise = 0d;

        for (var band = 0; band < Bands; band++)
        {
            var now = Math.Log(1d + Compression * power[band] / heard / (loudest + Silence));

            if (now > level[band] && hops > 0) rise += (now - level[band]) / Bands;

            level[band] = now;
            power[band] = 0d;
        }

        hops++;
        usual += Math.Max(Newest, 1d / hops) * (rise - usual);
        Strength = rise / (rise + UsualRises * usual + 1e-9);
    }
}
