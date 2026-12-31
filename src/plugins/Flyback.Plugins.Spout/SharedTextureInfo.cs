using System.Runtime.InteropServices;

namespace Flyback.Plugins.Spout;

/// <summary>What a Spout sender's own shared memory holds: Spout's <c>SharedTextureInfo</c>, 280 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal unsafe struct SharedTextureInfo
{
    /// <summary><c>DXGI_FORMAT_B8G8R8A8_UNORM</c>.</summary>
    public const uint Bgra = 87;

    public uint ShareHandle;
    public uint Width;
    public uint Height;
    public uint Format;
    public uint Usage;
    public fixed byte Description[256];
    public uint PartnerId;
}
