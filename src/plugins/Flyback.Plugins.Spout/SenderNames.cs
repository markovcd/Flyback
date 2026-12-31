using System.Text;

namespace Flyback.Plugins.Spout;

/// <summary>
/// Spout's list of senders as its shared memory lays it out: names of up to 255 bytes in
/// slots of <see cref="Slot"/>, sorted, the first empty slot ending the list.
/// </summary>
/// <remarks>
/// Names stay the bytes other programs wrote, in whatever code page they wrote them, so
/// writing the list back never changes a name this program did not make.
/// </remarks>
internal static class SenderNames
{
    /// <summary><c>SpoutMaxSenderNameLen</c>.</summary>
    public const int Slot = 256;

    /// <summary>The names in <paramref name="buffer"/>, in order.</summary>
    public static List<byte[]> Read(ReadOnlySpan<byte> buffer)
    {
        var names = new List<byte[]>();

        for (var at = 0; at + Slot <= buffer.Length; at += Slot)
        {
            var slot = buffer.Slice(at, Slot);
            var end = slot.IndexOf((byte)0);

            if (end == 0) break;

            names.Add((end < 0 ? slot[..(Slot - 1)] : slot[..end]).ToArray());
        }

        return names;
    }

    /// <summary>How many names <paramref name="buffer"/> has room for.</summary>
    public static int Room(ReadOnlySpan<byte> buffer) => buffer.Length / Slot;

    /// <summary>Writes <paramref name="names"/> sorted as Spout sorts them and ends the list. The caller makes sure they fit.</summary>
    public static void Write(Span<byte> buffer, IEnumerable<byte[]> names)
    {
        var sorted = names.Distinct(ByteComparer.Instance).Order(ByteComparer.Instance).ToList();

        if (sorted.Count > Room(buffer)) throw new ArgumentException("More senders than the list has room for.", nameof(names));

        var at = 0;

        foreach (var name in sorted)
        {
            var slot = buffer.Slice(at, Slot);
            slot.Clear();
            name.AsSpan(0, Math.Min(name.Length, Slot - 1)).CopyTo(slot);
            at += Slot;
        }

        if (at < buffer.Length) buffer[at] = 0;
    }

    /// <summary>
    /// The name a new sender takes: <paramref name="wanted"/> if nobody has it, otherwise with
    /// <c>_1</c>, <c>_2</c> and on added, as Spout's own senders do.
    /// </summary>
    public static string Free(string wanted, IReadOnlyCollection<byte[]> taken)
    {
        bool Taken(string name) => taken.Contains(Encoding.UTF8.GetBytes(name), ByteComparer.Instance);

        if (!Taken(wanted)) return wanted;

        for (var i = 1; ; i++)
            if (!Taken($"{wanted}_{i}")) return $"{wanted}_{i}";
    }

    /// <summary>
    /// A name a sender can take: its own memory is a Windows object named after it, so a
    /// backslash, a control character or the name of Spout's own memory is not allowed,
    /// and it is cut to leave room for a number. Anything left empty is <paramref name="fallback"/>.
    /// </summary>
    public static string Fit(string name, string fallback)
    {
        var cut = new string([.. name.Where(c => c != '\\' && !char.IsControl(c))]).Trim();

        while (Encoding.UTF8.GetByteCount(cut) > Slot - 16) cut = cut[..^1];

        return cut.Length == 0 || Reserved.Contains(cut, StringComparer.OrdinalIgnoreCase) ? fallback : cut;
    }

    /// <summary>The names of the memory every Spout program shares.</summary>
    private static readonly string[] Reserved = [SpoutFeed.ListName, SpoutFeed.ActiveName];

    /// <summary>Orders names byte by byte, as <c>std::set&lt;std::string&gt;</c> does.</summary>
    private sealed class ByteComparer : IComparer<byte[]>, IEqualityComparer<byte[]>
    {
        public static readonly ByteComparer Instance = new();

        public int Compare(byte[]? x, byte[]? y) => x.AsSpan().SequenceCompareTo(y);

        public bool Equals(byte[]? x, byte[]? y) => x.AsSpan().SequenceEqual(y);

        public int GetHashCode(byte[] obj)
        {
            var hash = new HashCode();
            hash.AddBytes(obj);
            return hash.ToHashCode();
        }
    }
}
