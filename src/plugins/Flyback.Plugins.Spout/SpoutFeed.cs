using System.Diagnostics;
using System.Text;
using Flyback.Plugins.Video;

namespace Flyback.Plugins.Spout;

/// <summary>
/// The picture shared as a Spout sender, as Spout's own senders do it: a shared texture, the
/// sender's name in Spout's list, and the texture's details in memory named for the sender.
/// </summary>
internal sealed unsafe class SpoutFeed : IVideoFeed
{
    /// <summary><c>SpoutSenderNames</c>.</summary>
    internal const string ListName = "SpoutSenderNames";

    /// <summary><c>ActiveSenderName</c>: the sender a receiver opens when none is picked.</summary>
    internal const string ActiveName = "ActiveSenderName";

    /// <summary>How many senders the list holds when this sender is the first to make it; Spout's own default.</summary>
    private const int MostSenders = 64;

    private readonly SharedTexture texture;
    private readonly SharedMemory? list;
    private readonly SharedMemory? info;
    private readonly SharedMemory? active;
    private readonly byte[] named;
    private bool listed;
    private bool closed;

    public SpoutFeed(VideoFormat format, string name)
    {
        texture = new SharedTexture(format.Width, format.Height);

        try
        {
            list = new SharedMemory(ListName, MostSenders * SenderNames.Slot);

            var wanted = SenderNames.Fit(name, SpoutVideoOutput.DefaultName);

            Name = list.Locked((at, length) =>
            {
                var buffer = new Span<byte>((void*)at, length);
                var taken = SenderNames.Read(buffer);
                var chosen = SenderNames.Free(wanted, taken);

                // A full list is left as it is, as Spout's own senders leave it: receivers can still open this one by name.
                if (taken.Count < SenderNames.Room(buffer))
                {
                    SenderNames.Write(buffer, [.. taken, Encoding.UTF8.GetBytes(chosen)]);
                    listed = true;
                }

                return chosen;
            });

            named = Encoding.UTF8.GetBytes(Name);

            info = new SharedMemory(Name, sizeof(SharedTextureInfo));
            info.Locked((at, _) =>
            {
                *(SharedTextureInfo*)at = Describe(texture);
                return 0;
            });

            active = new SharedMemory(ActiveName, SenderNames.Slot);
            active.Locked((at, length) =>
            {
                Point(new Span<byte>((void*)at, length), named);
                return 0;
            });
        }
        catch
        {
            Close();
            throw;
        }
    }

    /// <summary>The name the sender took, which may have a number added.</summary>
    internal string Name { get; } = "";

    public void Send(in VideoFrame frame)
    {
        ObjectDisposedException.ThrowIf(closed, this);
        texture.Write(frame.Bgra, frame.Stride);
    }

    public void Dispose()
    {
        if (closed) return;

        closed = true;
        Close();
    }

    /// <summary>Takes the name off Spout's list, pointing receivers at another sender if this was the one they open, and lets everything go.</summary>
    private void Close()
    {
        try
        {
            if (listed && list is not null)
            {
                list.Locked((at, length) =>
                {
                    var buffer = new Span<byte>((void*)at, length);
                    var left = SenderNames.Read(buffer).Where(n => !n.AsSpan().SequenceEqual(named)).ToList();
                    SenderNames.Write(buffer, left);

                    active?.Locked((point, size) =>
                    {
                        var pointed = new Span<byte>((void*)point, size);
                        if (left.Count > 0 && Pointed(pointed).SequenceEqual(named)) Point(pointed, left[0]);
                        return 0;
                    });

                    return 0;
                });
            }
        }
        finally
        {
            active?.Dispose();
            info?.Dispose();
            list?.Dispose();
            texture.Dispose();
        }
    }

    /// <summary>What Spout's <c>SetSenderInfo</c> writes: the texture, its size and format, and this program's path.</summary>
    internal static SharedTextureInfo Describe(SharedTexture texture)
    {
        var described = new SharedTextureInfo
        {
            ShareHandle = (uint)(long)texture.Handle,
            Width = (uint)texture.Width,
            Height = (uint)texture.Height,
            Format = SharedTextureInfo.Bgra,
        };

        var path = Encoding.UTF8.GetBytes(Environment.ProcessPath ?? Process.GetCurrentProcess().ProcessName);
        path.AsSpan(0, Math.Min(path.Length, 255)).CopyTo(new Span<byte>(described.Description, 256));

        return described;
    }

    /// <summary>The name the active sender's memory holds, as bytes.</summary>
    private static ReadOnlySpan<byte> Pointed(ReadOnlySpan<byte> at)
    {
        var name = at[..Math.Min(at.Length, SenderNames.Slot)];
        var end = name.IndexOf((byte)0);
        return end < 0 ? name : name[..end];
    }

    private static void Point(Span<byte> at, byte[] name)
    {
        at[..Math.Min(at.Length, SenderNames.Slot)].Clear();
        name.AsSpan(0, Math.Min(name.Length, SenderNames.Slot - 1)).CopyTo(at);
    }
}
