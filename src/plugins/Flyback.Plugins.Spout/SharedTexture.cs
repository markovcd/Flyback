using System.Runtime.InteropServices;
using Flyback.Plugins.Video;

namespace Flyback.Plugins.Spout;

/// <summary>
/// A Direct3D 11 texture of blue, green, red, alpha pixels that another program on the
/// PC opens by its share handle, on a device of its own.
/// </summary>
/// <remarks>Direct3D is reached through its COM tables; the slot numbers are those of <c>d3d11.h</c> and <c>dxgi.h</c>.</remarks>
internal sealed unsafe partial class SharedTexture : IDisposable
{
    private const int HardwareDriver = 1;
    private const int WarpDriver = 5;
    private const uint SdkVersion = 7;
    private const uint BgraSupport = 0x20;
    private const uint Shared = 0x2;
    private const uint RenderTarget = 0x20;
    private const uint ShaderResource = 0x8;

    private static readonly Guid DxgiResource = new("035f3ab4-482e-4e50-b41f-8a7f8bd8960b");

    private IntPtr device;
    private IntPtr context;
    private IntPtr texture;

    public SharedTexture(int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), "A texture needs both dimensions.");

        Width = width;
        Height = height;

        // A machine with no graphics card of its own, as a build server, still has Windows' software one.
        if (Create(HardwareDriver) < 0 && Create(WarpDriver) < 0)
            throw new InvalidOperationException("Direct3D 11 is not available here, so Spout cannot share the picture.");

        try
        {
            var description = new TextureDescription
            {
                Width = (uint)width,
                Height = (uint)height,
                MipLevels = 1,
                ArraySize = 1,
                Format = SharedTextureInfo.Bgra,
                SampleCount = 1,
                BindFlags = RenderTarget | ShaderResource,
                MiscFlags = Shared,
            };

            IntPtr made;
            Check(((delegate* unmanaged[Stdcall]<IntPtr, TextureDescription*, IntPtr, IntPtr*, int>)Slot(device, 5))(device, &description, IntPtr.Zero, &made), "make a shared texture");
            texture = made;

            IntPtr resource;
            var iid = DxgiResource;
            Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)Slot(texture, 0))(texture, &iid, &resource), "share the texture");

            try
            {
                IntPtr handle;
                Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)Slot(resource, 8))(resource, &handle), "share the texture");
                Handle = handle;
            }
            finally
            {
                Release(resource);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>What another program opens the texture by. Legacy share handles are 32-bit even in a 64-bit process, as Spout stores them.</summary>
    public IntPtr Handle { get; }

    /// <summary>Copies a frame in, top row first as <paramref name="stride"/> lays its rows out, and hands it to the graphics card.</summary>
    public void Write(ReadOnlySpan<byte> bgra, int stride)
    {
        ObjectDisposedException.ThrowIf(texture == IntPtr.Zero, this);

        FrameSize.Require(Width, Height, bgra, stride);

        fixed (byte* pixels = bgra)
        {
            // UpdateSubresource, then Flush, so another device sees the frame.
            ((delegate* unmanaged[Stdcall]<IntPtr, IntPtr, uint, void*, void*, uint, uint, void>)Slot(context, 48))(context, texture, 0, null, pixels, (uint)stride, 0);
            ((delegate* unmanaged[Stdcall]<IntPtr, void>)Slot(context, 111))(context);
        }
    }

    public void Dispose()
    {
        Release(texture);
        Release(context);
        Release(device);
        texture = context = device = IntPtr.Zero;
    }

    private int Create(int driver)
    {
        IntPtr made, immediate;
        var result = D3D11CreateDevice(IntPtr.Zero, driver, IntPtr.Zero, BgraSupport, null, 0, SdkVersion, &made, null, &immediate);

        if (result < 0) return result;

        device = made;
        context = immediate;
        return result;
    }

    /// <summary>The function in slot <paramref name="index"/> of a COM object's table.</summary>
    internal static IntPtr Slot(IntPtr com, int index) => (*(IntPtr**)com)[index];

    internal static void Release(IntPtr com)
    {
        if (com != IntPtr.Zero) ((delegate* unmanaged[Stdcall]<IntPtr, uint>)Slot(com, 2))(com);
    }

    internal static void Check(int result, string what)
    {
        if (result < 0) throw new InvalidOperationException($"Direct3D would not {what} (0x{result:X8}).");
    }

    /// <summary><c>D3D11_TEXTURE2D_DESC</c>.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct TextureDescription
    {
        public uint Width;
        public uint Height;
        public uint MipLevels;
        public uint ArraySize;
        public uint Format;
        public uint SampleCount;
        public uint SampleQuality;
        public uint Usage;
        public uint BindFlags;
        public uint CpuAccessFlags;
        public uint MiscFlags;
    }

    [LibraryImport("d3d11")]
    internal static partial int D3D11CreateDevice(IntPtr adapter, int driverType, IntPtr software, uint flags, int* featureLevels, uint levels, uint sdkVersion, IntPtr* device, int* level, IntPtr* context);
}
