using Flyback.Core;

namespace Flyback.Plugins.Tests.Voice;

/// <summary>What the Voice tests feed a module a sample at a time, and how they count what comes out.</summary>
internal static class Signals
{
    public static float[] Held(float level, int length = 2_400) =>
        [.. Enumerable.Repeat(level, length)];

    /// <summary>One to nought in a straight line, cubed — a stroke.</summary>
    public static float[] Falling(int length) =>
        [.. Enumerable.Range(0, length).Select(i => MathF.Pow(1f - i / (float)length, 3f))];

    public static float[] Tone(float hz, int length) =>
        [.. Enumerable.Range(0, length).Select(i => MathF.Sin(MathF.Tau * hz * i / GlobalConstants.SampleRate))];

    public static float[] Ramp(float from, float to, int length) =>
        [.. Enumerable.Range(0, length).Select(i => from + (to - from) * i / (length - 1f))];

    public static int Crossings(double[] signal)
    {
        var crossings = 0;
        for (var i = 1; i < signal.Length; i++)
            if (signal[i - 1] < 0d != signal[i] < 0d) crossings++;
        return crossings;
    }
}
