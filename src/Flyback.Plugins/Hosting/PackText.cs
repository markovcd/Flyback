using System.Text;

namespace Flyback.Plugins.Hosting;

/// <summary>A pack's text read from outside, a download or a picked file, no longer than <see cref="InstalledPacks.MostBytes"/>.</summary>
internal static class PackText
{
    private static readonly UTF8Encoding Strict = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Everything in <paramref name="stream"/>, stopping as soon as it is over the cap.</summary>
    /// <exception cref="InvalidDataException">It holds more than a pack may.</exception>
    public static async Task<byte[]> ReadAsync(Stream stream, CancellationToken cancel)
    {
        using var kept = new MemoryStream();
        var buffer = new byte[81920];

        int read;
        while ((read = await stream.ReadAsync(buffer, cancel)) > 0)
        {
            if (kept.Length + read > InstalledPacks.MostBytes)
                throw new InvalidDataException($"The pack is over {InstalledPacks.MostBytes / 1024} KB.");

            kept.Write(buffer, 0, read);
        }

        return kept.ToArray();
    }

    /// <summary><paramref name="bytes"/> as text without its byte order mark, or null where they are not UTF-8.</summary>
    public static string? Decode(byte[] bytes)
    {
        try
        {
            return Strict.GetString(bytes).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }
}
