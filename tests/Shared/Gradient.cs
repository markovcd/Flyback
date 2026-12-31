namespace Flyback.Tests;

/// <summary>A BGRA frame whose every pixel says where it is, so a flipped or shifted copy shows. Linked into each test project that needs it.</summary>
internal static class Gradient
{
    /// <summary>Blue is the column, green the row, red 200 and alpha opaque; rows are <paramref name="stride"/> bytes apart.</summary>
    public static byte[] Of(int width, int height, int stride)
    {
        var pixels = new byte[stride * height];

        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var at = y * stride + x * 4;
                pixels[at] = (byte)x;
                pixels[at + 1] = (byte)y;
                pixels[at + 2] = 200;
                pixels[at + 3] = 255;
            }

        return pixels;
    }
}
