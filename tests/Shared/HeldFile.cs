namespace Flyback.Tests;

/// <summary>A file something has open for reading while it is saved over, as another program would.</summary>
/// <remarks>
/// A save that writes over the file cuts it short under the reader, and leaves half of one behind when it
/// fails. One that swaps a whole file in leaves the reader the old one. Linked into each test project that needs it.
/// </remarks>
internal sealed class HeldFile : IDisposable
{
    private readonly string path;
    private readonly byte[] old;
    private readonly FileStream reading;

    public HeldFile(string path)
    {
        this.path = path;
        old = File.ReadAllBytes(path);
        reading = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
    }

    /// <summary>Whether what is at the path now is new, and the reader still reads all of the old one.</summary>
    public bool ReplacedWhole()
    {
        using var read = new MemoryStream();
        reading.Position = 0;
        reading.CopyTo(read);

        return read.ToArray().AsSpan().SequenceEqual(old) && !File.ReadAllBytes(path).AsSpan().SequenceEqual(old);
    }

    public void Dispose() => reading.Dispose();
}
