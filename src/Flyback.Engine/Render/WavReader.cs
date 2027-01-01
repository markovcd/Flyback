using System.Buffers.Binary;
using System.Text;
using Flyback.Core;
using Flyback.Core.Compile;

namespace Flyback.Engine.Render;

/// <summary>
/// Minimal RIFF/WAVE decoder, the counterpart to <see cref="WavWriter"/> and
/// written here for the same reason: reading a sample must work on a build server
/// with nothing installed.
/// </summary>
/// <remarks>
/// Mixed down to mono on the way in, because the op that reads one is scalar like
/// every other signal; anything wanting the two channels apart wants two modules.
/// PCM only — 8, 16, 24 and 32 bit integer, and 32 and 64 bit float — with
/// compressed payloads refused by name rather than guessed at. Chunks are walked
/// rather than assumed, because a file from an editor routinely carries LIST, cue
/// and fact chunks before the audio.
/// </remarks>
public static class WavReader
{
    /// <summary>Uncompressed integer PCM, which is what the format tag 1 means.</summary>
    private const int FormatPcm = 1;

    /// <summary>IEEE float, tag 3 — what an editor writes when it does not want to quantize.</summary>
    private const int FormatFloat = 3;

    /// <summary>
    /// Tag 0xFFFE: the real format is in an extension field, and the first two
    /// bytes of its GUID are one of the two above.
    /// </summary>
    private const int FormatExtensible = 0xFFFE;

    /// <summary>
    /// The longest clip this will load, in samples. Ten minutes at 48 kHz, which
    /// is far past anything anybody plays from a module and well short of a file
    /// that would exhaust memory before saying anything useful.
    /// </summary>
    public const int MostSamples = GlobalConstants.SampleRate * 60 * 10;

    /// <summary>
    /// How much of a <c>fmt </c> chunk is worth keeping: forty bytes covers the
    /// sixteen every WAVE has and the extension a 0xFFFE one adds, and nothing
    /// past that is read.
    /// </summary>
    private const int MostFormatBytes = 40;

    /// <summary>Whether bytes begin as a RIFF/WAVE file does.</summary>
    public static bool Looks(ReadOnlySpan<byte> head) =>
        head.Length >= 12 && head[..4].SequenceEqual("RIFF"u8) && head[8..12].SequenceEqual("WAVE"u8);

    public static LoadedSample? Read(string path, out SoundFault fault)
    {
        if (!File.Exists(path))
        {
            fault = SoundFault.Missing;
            return null;
        }

        try
        {
            using var file = File.OpenRead(path);
            return Read(file, out fault);
        }
        catch (IOException)
        {
            // Locked, or on a share that went away between the check and the
            // open. Indistinguishable from missing as far as a patch is
            // concerned, and said the same way.
            fault = SoundFault.Missing;
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            fault = SoundFault.Missing;
            return null;
        }
    }

    public static LoadedSample? Read(Stream input, out SoundFault fault)
    {
        fault = SoundFault.NotSound;

        var header = new byte[12];
        if (!Fill(input, header)) return null;

        if (Ascii(header, 0) != "RIFF" || Ascii(header, 8) != "WAVE") return null;

        var channels = 0;
        var rate = 0;
        var bits = 0;
        var format = 0;

        var chunk = new byte[8];
        Span<byte> body = stackalloc byte[MostFormatBytes];

        while (Fill(input, chunk))
        {
            var name = Ascii(chunk, 0);
            long size = BinaryPrimitives.ReadUInt32LittleEndian(chunk.AsSpan(4, 4));

            if (name == "fmt ")
            {
                if (size < 16) return null;

                // Only the front of it is read, and the length is a number in the
                // file: asking for what it claims is how a corrupt header becomes
                // an allocation of two gigabytes.
                var wanted = (int)Math.Min(size, MostFormatBytes);

                if (!Fill(input, body[..wanted])) return null;
                if (!Skip(input, size - wanted)) return null;

                format = BinaryPrimitives.ReadUInt16LittleEndian(body[..2]);
                channels = BinaryPrimitives.ReadUInt16LittleEndian(body.Slice(2, 2));
                rate = BinaryPrimitives.ReadInt32LittleEndian(body.Slice(4, 4));
                bits = BinaryPrimitives.ReadUInt16LittleEndian(body.Slice(14, 2));

                // The extension carries the real tag in the first two bytes of
                // its sub-format GUID, and the rest of the GUID is the same for
                // every one of them.
                if (format == FormatExtensible && wanted >= 26)
                    format = BinaryPrimitives.ReadUInt16LittleEndian(body.Slice(24, 2));
            }
            else if (name == "data")
            {
                if (channels <= 0 || rate <= 0)
                {
                    fault = SoundFault.NotSound;
                    return null;
                }

                // Held to what is actually behind it where that can be asked, for
                // the reason the format chunk is: the length is the file's word
                // and the buffer is ours. A program that wrote to a pipe never
                // knew the length, and left the largest there is.
                var behind = input.CanSeek ? Math.Min(size, input.Length - input.Position) : size;

                return Decode(input, behind, format, channels, bits, rate, out fault);
            }
            else
            {
                if (!Skip(input, size)) return null;
            }

            // Chunks are padded to an even length, and the pad byte is not
            // counted in the size — a file whose text chunk happens to be odd
            // would otherwise put every chunk after it one byte out.
            if ((size & 1) == 1 && !Skip(input, 1)) return null;
        }

        // Ran out before any audio. A header with no data chunk is a WAVE in
        // shape and not a sound.
        fault = SoundFault.Empty;
        return null;
    }

    private static LoadedSample? Decode(
        Stream input,
        long bytes,
        int format,
        int channels,
        int bits,
        int rate,
        out SoundFault fault)
    {
        var width = bits / 8;

        if (format is not (FormatPcm or FormatFloat) || width == 0)
        {
            fault = SoundFault.Unsupported;
            return null;
        }

        if (format == FormatPcm && bits is not (8 or 16 or 24 or 32))
        {
            fault = SoundFault.Unsupported;
            return null;
        }

        if (format == FormatFloat && bits is not (32 or 64))
        {
            fault = SoundFault.Unsupported;
            return null;
        }

        var frame = width * channels;
        var frames = (int)Math.Min(bytes / frame, MostSamples);

        if (frames <= 0)
        {
            fault = SoundFault.Empty;
            return null;
        }

        var samples = new float[frames];
        var raw = new byte[frame];

        for (var i = 0; i < frames; i++)
        {
            if (!Fill(input, raw))
            {
                // Truncated. What was read is still a sound, and a shorter one
                // is a better answer than none — the alternative is refusing a
                // file that plays perfectly in everything else.
                Array.Resize(ref samples, i);
                break;
            }

            var sum = 0d;
            for (var c = 0; c < channels; c++) sum += One(raw.AsSpan(c * width, width), format, bits);

            var mixed = (float)(sum / channels);

            // A float file can hold infinities and worse, which no filter after it would recover from.
            samples[i] = float.IsFinite(mixed) ? mixed : 0f;
        }

        if (samples.Length == 0)
        {
            fault = SoundFault.Empty;
            return null;
        }

        fault = SoundFault.None;
        return new LoadedSample(samples, rate);
    }

    /// <summary>One channel of one frame, as -1..1.</summary>
    private static double One(ReadOnlySpan<byte> raw, int format, int bits)
    {
        if (format == FormatFloat)
        {
            return bits == 32
                ? BinaryPrimitives.ReadSingleLittleEndian(raw)
                : BinaryPrimitives.ReadDoubleLittleEndian(raw);
        }

        return bits switch
        {
            // The one unsigned depth, and the reason it is: 8-bit WAVE predates
            // the convention every wider one follows.
            8 => (raw[0] - 128) / 128d,
            16 => BinaryPrimitives.ReadInt16LittleEndian(raw) / 32768d,
            24 => (raw[0] | (raw[1] << 8) | ((sbyte)raw[2] << 16)) / 8_388_608d,
            _ => BinaryPrimitives.ReadInt32LittleEndian(raw) / 2_147_483_648d,
        };
    }

    private static string Ascii(byte[] buffer, int at) => Encoding.ASCII.GetString(buffer, at, 4);

    /// <summary>Reads exactly as many bytes as the buffer wants, or answers no.</summary>
    private static bool Fill(Stream input, Span<byte> buffer)
    {
        var read = 0;

        while (read < buffer.Length)
        {
            var got = input.Read(buffer[read..]);
            if (got <= 0) return false;

            read += got;
        }

        return true;
    }

    private static bool Skip(Stream input, long bytes)
    {
        if (bytes == 0) return true;

        // Seeking where the stream allows it and reading where it does not, so
        // a file with a large chunk in front of the audio costs nothing and a
        // pipe still works.
        if (input.CanSeek)
        {
            if (input.Position + bytes > input.Length) return false;

            input.Seek(bytes, SeekOrigin.Current);
            return true;
        }

        var bin = new byte[(int)Math.Min(bytes, 4096)];

        while (bytes > 0)
        {
            var got = input.Read(bin, 0, (int)Math.Min(bytes, bin.Length));
            if (got <= 0) return false;

            bytes -= got;
        }

        return true;
    }
}
