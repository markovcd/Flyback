using Flyback.Core.Compile;

namespace Flyback.Engine.Render;

/// <summary>
/// A loaded clip standing in for the microphone, from its start and then silence, read at
/// <paramref name="sampleRate"/> whatever rate it was recorded at.
/// </summary>
/// <remarks>
/// What an offline render hears, since a file is the one input that sounds the same twice.
/// Read as it is asked for: a file that says it was recorded at one sample a second is a
/// thousand times longer at the render's rate.
/// </remarks>
public sealed class RecordedLineIn(LoadedSample clip, int sampleRate) : ILineInSource
{
    private long at;

    /// <inheritdoc />
    public void Next(out float left, out float right) => left = right = (float)clip.At(at++ / (double)sampleRate);
}
