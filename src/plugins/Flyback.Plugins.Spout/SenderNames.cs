using System.Text;

namespace Flyback.Plugins.Spout;

/// <summary>
/// Spout's list of senders as its shared memory lays it out: names of up to 255 bytes in
/// slots of <see cref="Slot"/>, sorted, the first empty slot ending the list.
/// </summary>
internal static class SenderNames
{
    /// <summary><c>SpoutMaxSenderNameLen</c>.</summary>
    public const int Slot = 256;

    /// <summary>The names in <paramref name="buffer"/>, in order.</summary>
    public static List<string> Read(ReadOnlySpan<byte> buffer)
    {
        var names = new List<string>();

        for (var at = 0; at + Slot <= buffer.Length; at += Slot)
        {
            var slot = buffer.Slice(at, Slot);
            var end = slot.IndexOf((byte)0);

            if (end == 0) break;

            names.Add(Encoding.UTF8.GetString(end < 0 ? slot[..(Slot - 1)] : slot[..end]));
        }

        return names;
    }

    /// <summary>Writes <paramref name="names"/> sorted as Spout sorts them, as many as fit, and ends the list.</summary>
    public static void Write(Span<byte> buffer, IEnumerable<string> names)
    {
        var sorted = names.Select(Encoding.UTF8.GetBytes).Distinct(ByteComparer.Instance).Order(ByteComparer.Instance).ToList();
        var at = 0;

        foreach (var name in sorted)
        {
            if (at + Slot > buffer.Length) return;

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
    public static string Free(string wanted, IReadOnlyCollection<string> taken)
    {
        if (!taken.Contains(wanted)) return wanted;

        for (var i = 1; ; i++)
            if (!taken.Contains($"{wanted}_{i}")) return $"{wanted}_{i}";
    }

    /// <summary>The longest name Spout takes, in bytes, cut at a whole character.</summary>
    public static string Fit(string name)
    {
        var cut = name;

        while (Encoding.UTF8.GetByteCount(cut) > Slot - 16) cut = cut[..^1];

        return cut;
    }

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
