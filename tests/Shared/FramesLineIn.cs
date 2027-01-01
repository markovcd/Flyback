using Flyback.Engine.Render;

namespace Flyback.Tests;

/// <summary>
/// Frames standing in for the microphone: one by one from the first, then silence. A mono
/// one is heard on both sides.
/// </summary>
/// <remarks>Linked into each test project that needs it rather than shared through a reference.</remarks>
/// <param name="lefts">The left channel, or the only one.</param>
/// <param name="rights">The right channel, or null for a mono clip.</param>
internal sealed class FramesLineIn(float[] lefts, float[]? rights = null) : ILineInSource
{
    private int at;

    /// <inheritdoc />
    public void Next(out float left, out float right)
    {
        if (at >= lefts.Length)
        {
            left = right = 0f;
            return;
        }

        left = lefts[at];
        right = rights is { } other && at < other.Length ? other[at] : left;
        at++;
    }
}
