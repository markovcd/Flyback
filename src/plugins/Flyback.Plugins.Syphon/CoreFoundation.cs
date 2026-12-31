using System.Runtime.InteropServices;

// Names follow the native API they bind.
// ReSharper disable InconsistentNaming

namespace Flyback.Plugins.Syphon;

/// <summary>The parts of macOS's CoreFoundation Syphon's protocol runs on: strings, run loops, message ports and distributed notifications.</summary>
internal static unsafe partial class CoreFoundation
{
    public const string Library = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";

    /// <summary><c>kCFNumberSInt32Type</c>.</summary>
    private const int SInt32 = 3;

    /// <summary><c>CFNotificationSuspensionBehaviorDeliverImmediately</c>.</summary>
    public const nint DeliverImmediately = 4;

    /// <summary><c>kCFMessagePortIsInvalid</c>: the other end has gone.</summary>
    public const int PortIsInvalid = -3;

    private static readonly IntPtr library = NativeLibrary.Load(Library);

    /// <summary><c>kCFRunLoopDefaultMode</c>.</summary>
    public static IntPtr DefaultMode { get; } = Constant("kCFRunLoopDefaultMode");

    public static IntPtr True { get; } = Constant("kCFBooleanTrue");

    private static readonly IntPtr dictionaryKeys = NativeLibrary.GetExport(library, "kCFTypeDictionaryKeyCallBacks");

    private static readonly IntPtr dictionaryValues = NativeLibrary.GetExport(library, "kCFTypeDictionaryValueCallBacks");

    private static readonly IntPtr arrayValues = NativeLibrary.GetExport(library, "kCFTypeArrayCallBacks");

    /// <summary>A constant object one of Apple's frameworks exports, which is never released.</summary>
    public static IntPtr Constant(string name, IntPtr from = default) =>
        Marshal.ReadIntPtr(NativeLibrary.GetExport(from == IntPtr.Zero ? library : from, name));

    /// <summary>A new string, which the caller releases.</summary>
    public static IntPtr String(string text)
    {
        fixed (char* chars = text) return CFStringCreateWithCharacters(IntPtr.Zero, chars, text.Length);
    }

    /// <summary>The text of a string, or null for anything that is not one.</summary>
    public static string? Text(IntPtr value)
    {
        if (value == IntPtr.Zero || CFGetTypeID(value) != CFStringGetTypeID()) return null;

        var length = CFStringGetLength(value);
        var chars = new char[length];

        fixed (char* into = chars) CFStringGetCharacters(value, new Range(0, length), into);

        return new string(chars);
    }

    /// <summary>A new number, which the caller releases.</summary>
    public static IntPtr Number(int value) => CFNumberCreate(IntPtr.Zero, SInt32, &value);

    /// <summary>A new dictionary of objects, which the caller releases; it holds its own references to them.</summary>
    public static IntPtr Dictionary(ReadOnlySpan<IntPtr> keys, ReadOnlySpan<IntPtr> values)
    {
        fixed (IntPtr* k = keys)
        fixed (IntPtr* v = values)
            return CFDictionaryCreate(IntPtr.Zero, k, v, keys.Length, dictionaryKeys, dictionaryValues);
    }

    /// <summary>A new array of objects, which the caller releases; it holds its own references to them.</summary>
    public static IntPtr Array(ReadOnlySpan<IntPtr> values)
    {
        fixed (IntPtr* v = values) return CFArrayCreate(IntPtr.Zero, v, values.Length, arrayValues);
    }

    [StructLayout(LayoutKind.Sequential)]
    public readonly record struct Range(nint Location, nint Length);

    /// <summary><c>CFMessagePortContext</c> and <c>CFRunLoopTimerContext</c>, which share a layout.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Context
    {
        public nint Version;
        public IntPtr Info;
        public IntPtr Retain;
        public IntPtr Release;
        public IntPtr CopyDescription;
    }

    /// <summary><c>CFRunLoopSourceContext</c>, version 0.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SourceContext
    {
        public nint Version;
        public IntPtr Info;
        public IntPtr Retain;
        public IntPtr Release;
        public IntPtr CopyDescription;
        public IntPtr Equal;
        public IntPtr Hash;
        public IntPtr Schedule;
        public IntPtr Cancel;
        public IntPtr Perform;
    }

    [LibraryImport(Library)] public static partial void CFRelease(IntPtr value);
    [LibraryImport(Library)] public static partial IntPtr CFRetain(IntPtr value);
    [LibraryImport(Library)] private static partial nuint CFGetTypeID(IntPtr value);
    [LibraryImport(Library)] private static partial nuint CFStringGetTypeID();
    [LibraryImport(Library)] private static partial IntPtr CFStringCreateWithCharacters(IntPtr allocator, char* chars, nint length);
    [LibraryImport(Library)] private static partial nint CFStringGetLength(IntPtr value);
    [LibraryImport(Library)] private static partial void CFStringGetCharacters(IntPtr value, Range range, char* into);
    [LibraryImport(Library)] private static partial IntPtr CFNumberCreate(IntPtr allocator, nint type, void* value);
    [LibraryImport(Library)] private static partial IntPtr CFDictionaryCreate(IntPtr allocator, IntPtr* keys, IntPtr* values, nint count, IntPtr keyCallBacks, IntPtr valueCallBacks);
    [LibraryImport(Library)] private static partial IntPtr CFArrayCreate(IntPtr allocator, IntPtr* values, nint count, IntPtr callBacks);

    [LibraryImport(Library)] public static partial IntPtr CFRunLoopGetCurrent();
    [LibraryImport(Library)] public static partial void CFRunLoopRun();
    [LibraryImport(Library)] public static partial void CFRunLoopStop(IntPtr loop);
    [LibraryImport(Library)] public static partial void CFRunLoopWakeUp(IntPtr loop);
    [LibraryImport(Library)] public static partial void CFRunLoopAddSource(IntPtr loop, IntPtr source, IntPtr mode);
    [LibraryImport(Library)] public static partial IntPtr CFRunLoopSourceCreate(IntPtr allocator, nint order, SourceContext* context);
    [LibraryImport(Library)] public static partial void CFRunLoopSourceSignal(IntPtr source);
    [LibraryImport(Library)] public static partial void CFRunLoopSourceInvalidate(IntPtr source);
    [LibraryImport(Library)] public static partial double CFAbsoluteTimeGetCurrent();
    [LibraryImport(Library)] public static partial IntPtr CFRunLoopTimerCreate(IntPtr allocator, double fireDate, double interval, nuint flags, nint order, delegate* unmanaged<IntPtr, IntPtr, void> callout, Context* context);
    [LibraryImport(Library)] public static partial void CFRunLoopAddTimer(IntPtr loop, IntPtr timer, IntPtr mode);
    [LibraryImport(Library)] public static partial void CFRunLoopTimerInvalidate(IntPtr timer);

    [LibraryImport(Library)] public static partial IntPtr CFMessagePortCreateLocal(IntPtr allocator, IntPtr name, delegate* unmanaged<IntPtr, int, IntPtr, IntPtr, IntPtr> callout, Context* context, byte* shouldFreeInfo);
    [LibraryImport(Library)] public static partial IntPtr CFMessagePortCreateRemote(IntPtr allocator, IntPtr name);
    [LibraryImport(Library)] public static partial IntPtr CFMessagePortCreateRunLoopSource(IntPtr allocator, IntPtr port, nint order);
    [LibraryImport(Library)] public static partial int CFMessagePortSendRequest(IntPtr remote, int messageId, IntPtr data, double sendTimeout, double receiveTimeout, IntPtr replyMode, IntPtr* returnData);
    [LibraryImport(Library)] public static partial void CFMessagePortInvalidate(IntPtr port);

    [LibraryImport(Library)] public static partial IntPtr CFNotificationCenterGetDistributedCenter();
    [LibraryImport(Library)] public static partial void CFNotificationCenterPostNotification(IntPtr center, IntPtr name, IntPtr @object, IntPtr userInfo, byte deliverImmediately);
    [LibraryImport(Library)] public static partial void CFNotificationCenterAddObserver(IntPtr center, IntPtr observer, delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr, void> callBack, IntPtr name, IntPtr @object, nint suspensionBehavior);
    [LibraryImport(Library)] public static partial void CFNotificationCenterRemoveEveryObserver(IntPtr center, IntPtr observer);
}
