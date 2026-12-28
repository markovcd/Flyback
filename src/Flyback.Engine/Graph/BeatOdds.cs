namespace Flyback.Engine.Graph;

/// <summary>
/// Where the beat most likely is and how fast it goes, given how strongly the sound has
/// been starting: the odds of every tempo and every place in the beat, kept at once.
/// </summary>
/// <remarks>
/// The bar pointer model of Whiteley, Cemgil and Godsill (2006), on the grid of Krebs,
/// Böck and Widmer (2015), for one beat: a state is a beat's length in hops and how many
/// of them have gone by. Each hop every state moves on by one; one at its end starts a
/// beat of about the same length. A sudden sound is likely at the start of a beat and
/// unlikely elsewhere, so states the music agrees with gain on the rest. No single hit
/// decides anything, which is how a beat is found with no drum to mark it.
/// </remarks>
internal sealed class BeatOdds
{
    /// <summary>The fastest and slowest beat considered, in hops: 180 and 57 beats a minute.</summary>
    private const int Shortest = 33, Longest = 105;

    private const int Lengths = Longest - Shortest + 1;

    /// <summary>The share of a beat, one over this, in which a sound counts as landing on it.</summary>
    private const int OnBeat = 16;

    /// <summary>How firmly a beat keeps the length of the one before: a tenth longer or shorter is e to the minus ten.</summary>
    private const double Steadiness = 100d;

    /// <summary>The largest change of length worth following from one beat to the next.</summary>
    private const double Furthest = 0.12;

    /// <summary>The tempo it leans toward before it has heard anything, and how many octaves off is one deviation.</summary>
    private const double Likeliest = 120d, Octaves = 0.7;

    /// <summary>How sure one hop may be either way.</summary>
    private const double Doubt = 0.03;

    /// <summary>How near the likeliest state, in tempo and in share of a beat, another counts as agreeing with it.</summary>
    private const double SameTempo = 0.06, SamePlace = 0.1;

    /// <summary>How many hops go by between putting the odds back to a sum of one.</summary>
    private const int Tidying = 25;

    /// <summary>The least any state is left with when tidied, so none is ever ruled out for good.</summary>
    private const double Least = 1e-12;

    /// <summary>Each length's odds, one beat after another, turned so that <see cref="starts"/> says which cell is the start of the beat.</summary>
    private readonly double[] odds;

    private readonly int[] rows = new int[Lengths];
    private readonly int[] starts = new int[Lengths];
    private readonly double[] ending = new double[Lengths];
    private readonly double[] beginning = new double[Lengths];
    private readonly double[] moves = new double[Lengths * Lengths];

    private double total = 1d;
    private int untidied;

    public BeatOdds()
    {
        var cells = 0;

        for (var row = 0; row < Lengths; row++)
        {
            rows[row] = cells;
            cells += Shortest + row;

            var sum = 0d;

            for (var next = 0; next < Lengths; next++)
            {
                var change = Math.Abs((Shortest + next) / (double)(Shortest + row) - 1d);
                if (change <= Furthest) sum += moves[row * Lengths + next] = Math.Exp(-Steadiness * change);
            }

            for (var next = 0; next < Lengths; next++) moves[row * Lengths + next] /= sum;
        }

        odds = new double[cells];
        Reset();
    }

    /// <summary>The likeliest length of a beat, in hops.</summary>
    public double Length { get; private set; }

    /// <summary>How far through the beat it likely is, from 0 to just short of 1.</summary>
    public double Phase { get; private set; }

    /// <summary>The share of the odds that agree with <see cref="Length"/> and <see cref="Phase"/>, from 0 to 1.</summary>
    public double Certainty { get; private set; }

    /// <summary>Forgets what it heard: every place in the beat is as likely, and the tempos lean toward <see cref="Likeliest"/>.</summary>
    public void Reset()
    {
        for (var row = 0; row < Lengths; row++)
        {
            var length = Shortest + row;
            var off = Math.Log2(60d * OnsetStrength.HopsPerSecond / length / Likeliest) / Octaves;

            starts[row] = 0;
            odds.AsSpan(rows[row], length).Fill(Math.Exp(-0.5 * off * off) / length);
        }

        Tidy();
        Read();
    }

    /// <summary>Moves on by a hop whose sound started as strongly as <paramref name="strength"/>, from 0 to 1.</summary>
    public void Hear(double strength)
    {
        Move();

        var sure = Math.Clamp(strength, Doubt, 1d - Doubt);
        Weigh(sure * (OnBeat - 1) / (1d - sure));

        if (++untidied >= Tidying) Tidy();

        Read();
    }

    /// <summary>Every state on by one hop, those at their end into beats of about the same length.</summary>
    private void Move()
    {
        for (var row = 0; row < Lengths; row++)
        {
            var length = Shortest + row;

            // The cell of the last hop of the beat is the one that becomes the first.
            starts[row] = (starts[row] + length - 1) % length;
            ending[row] = odds[rows[row] + starts[row]];
        }

        Array.Clear(beginning);

        for (var row = 0; row < Lengths; row++)
        {
            var reach = (int)((Shortest + row) * Furthest);
            var last = Math.Min(Lengths - 1, row + reach);

            for (var next = Math.Max(0, row - reach); next <= last; next++)
                beginning[next] += ending[row] * moves[row * Lengths + next];
        }

        for (var row = 0; row < Lengths; row++) odds[rows[row] + starts[row]] = beginning[row];
    }

    /// <summary>
    /// Makes every state on the beat <paramref name="times"/> as likely against the rest.
    /// Only those are touched, since only the odds between states matter.
    /// </summary>
    private void Weigh(double times)
    {
        for (var row = 0; row < Lengths; row++)
        {
            var length = Shortest + row;

            for (var hop = 0; hop * OnBeat < length; hop++)
            {
                ref var state = ref odds[rows[row] + (starts[row] + hop) % length];

                total += state * (times - 1d);
                state *= times;
            }
        }
    }

    /// <summary>Puts the odds back to a sum of one, before they run out of a double's range.</summary>
    private void Tidy()
    {
        var sum = 0d;
        foreach (var state in odds) sum += state;

        var kept = 0d;
        for (var i = 0; i < odds.Length; i++) kept += odds[i] = Math.Max(odds[i] / sum, Least);

        total = kept;
        untidied = 0;
    }

    /// <summary>Reads the likeliest state, as the mean of those that agree with it, which is finer than a hop.</summary>
    private void Read()
    {
        var best = 0;

        for (var i = 1; i < odds.Length; i++)
            if (odds[i] > odds[best])
                best = i;

        var at = Array.BinarySearch(rows, best);
        if (at < 0) at = ~at - 1;

        var likely = Shortest + at;
        var place = PlaceOf(at, best - rows[at]);
        var agreeing = 0d;
        var lengths = 0d;
        var places = 0d;

        for (var row = Math.Max(0, at - (int)(likely * SameTempo)); row <= Math.Min(Lengths - 1, at + (int)(likely * SameTempo)); row++)
        {
            var length = Shortest + row;
            var from = (int)Math.Ceiling((place - SamePlace) * length);
            var until = (int)Math.Floor((place + SamePlace) * length);

            for (var hop = from; hop <= until; hop++)
            {
                var state = odds[rows[row] + (starts[row] + hop + length) % length];

                agreeing += state;
                lengths += state * length;
                places += state * hop / length;
            }
        }

        Length = lengths / agreeing;
        Phase = places / agreeing - Math.Floor(places / agreeing);
        Certainty = Math.Min(1d, agreeing / total);
    }

    /// <summary>How far through its beat the state in a row's <paramref name="cell"/> is.</summary>
    private double PlaceOf(int row, int cell)
    {
        var length = Shortest + row;

        return (cell - starts[row] + length) % length / (double)length;
    }
}
