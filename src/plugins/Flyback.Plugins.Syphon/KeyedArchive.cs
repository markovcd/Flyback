using System.Runtime.InteropServices;

// Names follow the native API they bind.
// ReSharper disable InconsistentNaming

namespace Flyback.Plugins.Syphon;

/// <summary>
/// Objects packed the way Syphon's messages carry them, by Foundation's own
/// <c>NSKeyedArchiver</c>, so the bytes are exactly what a Syphon client expects.
/// </summary>
internal static partial class KeyedArchive
{
    private const string ObjectiveC = "/usr/lib/libobjc.A.dylib";

    private const string Foundation = "/System/Library/Frameworks/Foundation.framework/Foundation";

    static KeyedArchive() => NativeLibrary.Load(Foundation);

    /// <summary>A Foundation class, by name.</summary>
    public static IntPtr Class(string name) => GetClass(name);

    /// <summary>A new number object, which the caller releases.</summary>
    public static IntPtr Number(uint value)
    {
        var pool = PoolPush();

        try
        {
            return CoreFoundation.CFRetain(SendUInt(GetClass("NSNumber"), Selector("numberWithUnsignedInt:"), value));
        }
        finally
        {
            PoolPop(pool);
        }
    }

    /// <summary>The archive of <paramref name="value"/> as a new data object, which the caller releases.</summary>
    public static IntPtr Archive(IntPtr value)
    {
        var pool = PoolPush();

        try
        {
            var data = SendArchive(GetClass("NSKeyedArchiver"), Selector("archivedDataWithRootObject:requiringSecureCoding:error:"), value, 1, IntPtr.Zero);

            if (data == IntPtr.Zero) throw new InvalidOperationException("Foundation would not archive a message for Syphon.");

            return CoreFoundation.CFRetain(data);
        }
        finally
        {
            PoolPop(pool);
        }
    }

    /// <summary>
    /// What <paramref name="data"/> holds if it is an archive of one object of <paramref name="kind"/>,
    /// as a new reference the caller releases, or zero for anything else.
    /// </summary>
    /// <remarks>Foundation's secure decoding refuses every class but <paramref name="kind"/>, so another program's bytes cannot make it build anything else.</remarks>
    public static IntPtr Unarchive(IntPtr data, IntPtr kind)
    {
        if (data == IntPtr.Zero) return IntPtr.Zero;

        var pool = PoolPush();

        try
        {
            var value = SendUnarchive(GetClass("NSKeyedUnarchiver"), Selector("unarchivedObjectOfClass:fromData:error:"), kind, data, IntPtr.Zero);

            return value == IntPtr.Zero ? IntPtr.Zero : CoreFoundation.CFRetain(value);
        }
        finally
        {
            PoolPop(pool);
        }
    }

    [LibraryImport(ObjectiveC, EntryPoint = "objc_getClass", StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr GetClass(string name);

    [LibraryImport(ObjectiveC, EntryPoint = "sel_registerName", StringMarshalling = StringMarshalling.Utf8)]
    private static partial IntPtr Selector(string name);

    /// <summary>Opens a pool that whatever Foundation autoreleases on this thread goes into until <see cref="PoolPop"/>.</summary>
    [LibraryImport(ObjectiveC, EntryPoint = "objc_autoreleasePoolPush")]
    internal static partial IntPtr PoolPush();

    [LibraryImport(ObjectiveC, EntryPoint = "objc_autoreleasePoolPop")]
    internal static partial void PoolPop(IntPtr pool);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static partial IntPtr SendUInt(IntPtr receiver, IntPtr selector, uint value);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static partial IntPtr SendArchive(IntPtr receiver, IntPtr selector, IntPtr root, byte secure, IntPtr error);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static partial IntPtr SendUnarchive(IntPtr receiver, IntPtr selector, IntPtr kind, IntPtr data, IntPtr error);
}
