using System.Text;

namespace Flyback.Editor.Hubs;

/// <summary>A patch or bundle file already read, on its way to being opened.</summary>
/// <param name="Name">What the document is called once it is open.</param>
/// <param name="FileName">The file's name, whose extension says which kind it is.</param>
/// <param name="Path">Where it is on this machine, which the files it names are measured from, or null where it is nowhere on it.</param>
/// <param name="Reopen">What a restart opens to bring it back, or null where nothing names it.</param>
internal sealed record PatchBytes(string Name, string FileName, byte[] Bytes, string? Path = null, Reopen? Reopen = null)
{
    /// <summary>What a patch file says, in whichever Unicode encoding its first bytes mark.</summary>
    public string Text()
    {
        using var reader = new StreamReader(new MemoryStream(Bytes, writable: false), Encoding.UTF8);

        return reader.ReadToEnd();
    }
}
