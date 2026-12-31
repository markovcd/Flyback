using System.Runtime.InteropServices;
using System.Text;

namespace Flyback.Plugins.Spout;

/// <summary>A named block of memory every program on the PC can open, and the mutex Spout guards it with (<c>SpoutSharedMemory</c>).</summary>
internal sealed unsafe partial class SharedMemory : IDisposable
{
    private const uint ReadWrite = 0x04;
    private const uint AllAccess = 0xF001F;
    private const uint WaitTimeout = 0x102;
    private const uint Abandoned = 0x80;

    private IntPtr map;
    private IntPtr mutex;
    private byte* view;

    /// <summary>Opens the block called <paramref name="name"/>, making it <paramref name="size"/> bytes long if nobody has.</summary>
    public SharedMemory(string name, int size)
    {
        map = CreateFileMappingA(-1, IntPtr.Zero, ReadWrite, 0, (uint)size, Ansi(name));
        if (map == IntPtr.Zero) throw new InvalidOperationException($"Windows would not share the memory Spout calls {name}.");

        view = (byte*)MapViewOfFile(map, AllAccess, 0, 0, 0);
        mutex = CreateMutexA(IntPtr.Zero, 0, Ansi(name + "_mutex"));

        if (view == null || mutex == IntPtr.Zero)
        {
            Dispose();
            throw new InvalidOperationException($"Windows would not share the memory Spout calls {name}.");
        }

        // A block another program made first keeps the size it was made with.
        Basic info;
        Length = VirtualQuery(view, &info, sizeof(Basic)) != 0 ? (int)Math.Min((long)info.RegionSize, int.MaxValue) : size;
    }

    /// <summary>How many bytes the block holds.</summary>
    public int Length { get; }

    /// <summary>Runs <paramref name="use"/> on the block while holding its mutex, as long as it can be had within a second.</summary>
    public T Locked<T>(Func<IntPtr, int, T> use)
    {
        ObjectDisposedException.ThrowIf(view == null, this);

        var waited = WaitForSingleObject(mutex, 1000);
        if (waited == WaitTimeout) throw new TimeoutException("Another Spout program held the sender list for over a second.");
        if (waited is not (0 or Abandoned)) throw new InvalidOperationException("Windows would not let Spout's shared memory be locked.");

        try
        {
            return use((IntPtr)view, Length);
        }
        finally
        {
            ReleaseMutex(mutex);
        }
    }

    public void Dispose()
    {
        if (view != null) UnmapViewOfFile(view);
        if (map != IntPtr.Zero) CloseHandle(map);
        if (mutex != IntPtr.Zero) CloseHandle(mutex);

        view = null;
        map = IntPtr.Zero;
        mutex = IntPtr.Zero;
    }

    /// <summary>A name as Windows' narrow calls take it, ended by a zero.</summary>
    private static byte[] Ansi(string name) => Encoding.UTF8.GetBytes(name + "\0");

    [StructLayout(LayoutKind.Sequential)]
    private struct Basic
    {
        public IntPtr BaseAddress;
        public IntPtr AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public nuint RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    [LibraryImport("kernel32", SetLastError = true)]
    private static partial IntPtr CreateFileMappingA(nint file, IntPtr attributes, uint protect, uint sizeHigh, uint sizeLow, byte[] name);

    [LibraryImport("kernel32", SetLastError = true)]
    private static partial IntPtr MapViewOfFile(IntPtr map, uint access, uint offsetHigh, uint offsetLow, nuint bytes);

    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnmapViewOfFile(void* view);

    [LibraryImport("kernel32", SetLastError = true)]
    private static partial IntPtr CreateMutexA(IntPtr attributes, int initialOwner, byte[] name);

    [LibraryImport("kernel32")]
    private static partial uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ReleaseMutex(IntPtr mutex);

    [LibraryImport("kernel32")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr handle);

    [LibraryImport("kernel32")]
    private static partial nuint VirtualQuery(void* address, Basic* info, nint length);
}
