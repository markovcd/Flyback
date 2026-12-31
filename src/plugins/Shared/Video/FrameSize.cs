namespace Flyback.Plugins.Video;

/// <summary>Whether a frame's pixels cover the size an output was opened for, checked by every output before it copies them.</summary>
internal static class FrameSize
{
    /// <exception cref="ArgumentException">The rows are narrower than the width, or there are too few of them.</exception>
    public static void Require(int width, int height, ReadOnlySpan<byte> bgra, int stride)
    {
        if (stride < width * 4 || bgra.Length < (long)stride * (height - 1) + width * 4)
            throw new ArgumentException($"A frame of {width}x{height} needs more pixels than were sent.", nameof(bgra));
    }
}
