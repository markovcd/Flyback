using System.Runtime.InteropServices;

namespace Flyback.Plugins.Apple;

/// <summary>Strings to and from Core Foundation, which every Apple framework a plugin calls names things in.</summary>
/// <remarks>Each entry point is resolved on first use, so an assembly holding this still loads elsewhere.</remarks>
internal static unsafe partial class CFStrings
{
    private const string Library = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    /// <summary>A new string, which the caller releases.</summary>
    public static IntPtr Make(string text)
    {
        fixed (char* chars = text) return CFStringCreateWithCharacters(IntPtr.Zero, chars, text.Length);
    }

    /// <summary>The text of a string, or null for nothing, anything that is not a string, or one longer than <paramref name="longest"/>.</summary>
    public static string? Read(IntPtr value, int longest = 4096)
    {
        if (value == IntPtr.Zero || CFGetTypeID(value) != CFStringGetTypeID()) return null;

        var length = CFStringGetLength(value);

        if (length > longest) return null;

        var chars = new char[length];

        fixed (char* into = chars) CFStringGetCharacters(value, new Range(0, length), into);

        return new string(chars);
    }

    /// <summary>Releases any Core Foundation object, if there is one.</summary>
    public static void Release(IntPtr value)
    {
        if (value != IntPtr.Zero) CFRelease(value);
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Range(nint Location, nint Length);

    [LibraryImport(Library)] private static partial void CFRelease(IntPtr value);
    [LibraryImport(Library)] private static partial nuint CFGetTypeID(IntPtr value);
    [LibraryImport(Library)] private static partial nuint CFStringGetTypeID();
    [LibraryImport(Library)] private static partial IntPtr CFStringCreateWithCharacters(IntPtr allocator, char* chars, nint length);
    [LibraryImport(Library)] private static partial nint CFStringGetLength(IntPtr value);
    [LibraryImport(Library)] private static partial void CFStringGetCharacters(IntPtr value, Range range, char* into);
}
