using System.Runtime.InteropServices;

namespace Flyback.Plugins.Syphon;

/// <summary>
/// An IOSurface of blue, green, red, alpha pixels, bottom row first as OpenGL lays a
/// texture out, which is how Syphon clients draw it, that another program on the same Mac
/// looks up by its id.
/// </summary>
internal sealed unsafe partial class SharedSurface : IDisposable
{
    private const string Library = "/System/Library/Frameworks/IOSurface.framework/IOSurface";

    /// <summary><c>kCVPixelFormatType_32BGRA</c>.</summary>
    private const int Bgra = 0x42475241;

    private static readonly IntPtr library = NativeLibrary.Load(Library);

    private IntPtr surface;

    public SharedSurface(int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width), "A surface needs both dimensions.");

        Width = width;
        Height = height;

        // Global, so a client in another process finds it by id alone, as Syphon's own servers make theirs.
        var keys = new[] { Key("kIOSurfaceIsGlobal"), Key("kIOSurfaceWidth"), Key("kIOSurfaceHeight"), Key("kIOSurfacePixelFormat"), Key("kIOSurfaceBytesPerElement") };
        var numbers = new[] { CoreFoundation.Number(width), CoreFoundation.Number(height), CoreFoundation.Number(Bgra), CoreFoundation.Number(4) };

        try
        {
            var attributes = CoreFoundation.Dictionary(keys, [CoreFoundation.True, .. numbers]);

            try
            {
                surface = IOSurfaceCreate(attributes);
            }
            finally
            {
                CoreFoundation.CFRelease(attributes);
            }
        }
        finally
        {
            foreach (var number in numbers) CoreFoundation.CFRelease(number);
        }

        if (surface == IntPtr.Zero) throw new InvalidOperationException($"macOS would not make a shared picture of {width}x{height}.");

        Id = IOSurfaceGetID(surface);
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>What another program looks the surface up by.</summary>
    public uint Id { get; }

    /// <summary>Copies a frame in, top row first as <paramref name="stride"/> lays its rows out, turning it bottom row first.</summary>
    public void Write(ReadOnlySpan<byte> bgra, int stride)
    {
        ObjectDisposedException.ThrowIf(surface == IntPtr.Zero, this);

        var row = Width * 4;

        if (stride < row || bgra.Length < (long)stride * (Height - 1) + row)
            throw new ArgumentException($"A frame of {Width}x{Height} needs more pixels than were sent.", nameof(bgra));

        if (IOSurfaceLock(surface, 0, null) != 0) throw new InvalidOperationException("macOS would not let the shared picture be written.");

        try
        {
            var into = (byte*)IOSurfaceGetBaseAddress(surface);
            var pitch = (int)IOSurfaceGetBytesPerRow(surface);

            for (var y = 0; y < Height; y++)
                bgra.Slice(y * stride, row).CopyTo(new Span<byte>(into + (long)(Height - 1 - y) * pitch, row));
        }
        finally
        {
            IOSurfaceUnlock(surface, 0, null);
        }
    }

    public void Dispose()
    {
        if (surface == IntPtr.Zero) return;

        CoreFoundation.CFRelease(surface);
        surface = IntPtr.Zero;
    }

    private static IntPtr Key(string name) => CoreFoundation.Constant(name, library);

    [LibraryImport(Library)] private static partial IntPtr IOSurfaceCreate(IntPtr properties);
    [LibraryImport(Library)] private static partial uint IOSurfaceGetID(IntPtr surface);
    [LibraryImport(Library)] private static partial int IOSurfaceLock(IntPtr surface, uint options, uint* seed);
    [LibraryImport(Library)] private static partial void IOSurfaceUnlock(IntPtr surface, uint options, uint* seed);
    [LibraryImport(Library)] private static partial IntPtr IOSurfaceGetBaseAddress(IntPtr surface);
    [LibraryImport(Library)] private static partial nuint IOSurfaceGetBytesPerRow(IntPtr surface);
}
