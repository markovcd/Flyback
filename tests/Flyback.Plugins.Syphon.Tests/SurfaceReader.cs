using System.Runtime.InteropServices;
using Flyback.Plugins.Syphon;
using Flyback.Plugins.Apple;

namespace Flyback.Plugins.Syphon.Tests;

/// <summary>A shared surface read back by its id, as a client in another program finds it.</summary>
internal static unsafe partial class SurfaceReader
{
    private const string Library = "/System/Library/Frameworks/IOSurface.framework/IOSurface";

    /// <summary>The surface's pixels in the order they are stored, rows packed.</summary>
    public static (int Width, int Height, byte[] Bgra) Read(uint id)
    {
        var found = IOSurfaceLookup(id);

        if (found == IntPtr.Zero) throw new InvalidOperationException($"No shared surface has the id {id}.");

        try
        {
            var width = (int)IOSurfaceGetWidth(found);
            var height = (int)IOSurfaceGetHeight(found);
            var pixels = new byte[width * height * 4];

            if (IOSurfaceLock(found, 1, null) != 0) throw new InvalidOperationException("The shared surface would not lock.");

            try
            {
                var from = (byte*)IOSurfaceGetBaseAddress(found);
                var pitch = (int)IOSurfaceGetBytesPerRow(found);

                for (var y = 0; y < height; y++)
                    new ReadOnlySpan<byte>(from + (long)y * pitch, width * 4).CopyTo(pixels.AsSpan(y * width * 4));
            }
            finally
            {
                IOSurfaceUnlock(found, 1, null);
            }

            return (width, height, pixels);
        }
        finally
        {
            CFStrings.Release(found);
        }
    }

    [LibraryImport(Library)] private static partial IntPtr IOSurfaceLookup(uint id);
    [LibraryImport(Library)] private static partial nuint IOSurfaceGetWidth(IntPtr surface);
    [LibraryImport(Library)] private static partial nuint IOSurfaceGetHeight(IntPtr surface);
    [LibraryImport(Library)] private static partial int IOSurfaceLock(IntPtr surface, uint options, uint* seed);
    [LibraryImport(Library)] private static partial void IOSurfaceUnlock(IntPtr surface, uint options, uint* seed);
    [LibraryImport(Library)] private static partial IntPtr IOSurfaceGetBaseAddress(IntPtr surface);
    [LibraryImport(Library)] private static partial nuint IOSurfaceGetBytesPerRow(IntPtr surface);
}
